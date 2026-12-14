# WinZip AES 语料（issue #91 / issue #98）

## 一、密码编码语料（issue #91）

这两个包用来回归「同一密码、不同密码字节编码」的 WinZip AES 读取行为。
内容与密码完全相同，**唯一差别是写入时密码被编码成什么字节**：

| 文件 | 密码 `测试A123` 的字节 | 大小 |
|---|---|---|
| `aes-utf8.zip` | `E6 B5 8B E8 AF 95 41 31 32 33`（UTF-8） | 203 B |
| `aes-gbk.zip` | `B2 E2 CA D4 41 31 32 33`（GBK / CP936） | 203 B |

两个包内都只有一条 `样本.txt`（33 B，内容 `MantisZip password encoding test\n`），
格式为 WinZip AES-256 + Deflate（0x9901：`version=2`、`vendor=AE`、`strength=3`、`actualMethod=8`）。

## 生成脚本

issue #91 报告者给出的原脚本（`pyzipper`）：

```python
import pyzipper

for codec in ("gbk", "utf-8"):
    with pyzipper.AESZipFile(f"aes-{codec}.zip", "w",
        compression=pyzipper.ZIP_DEFLATED, encryption=pyzipper.WZ_AES) as z:
        z.setencryption(pyzipper.WZ_AES, nbits=256)
        z.setpassword("测试A123".encode(codec))
        z.writestr("样本.txt", "MantisZip password encoding test\n")
```

注意 `setpassword` 收的是 **bytes**，所以 `encode("gbk")` 与 `encode("utf-8")` 会写出
两个 verifier 与密钥都不同、但密码字符串相同的包。这正是缺陷的判定面。

## 期望行为（修复后）

- `ZipEntryAccess.OpenReadStream` / `WriteTo`：两个包都能解出 `样本.txt`，内容逐字节一致
- `ZipEntryAccess.VerifyAesPassword`：正确密码两个包都 `true`，错密码 `false`
- `ZipEngine.TestArchiveAsync`：两个包都 `true`
- 错密码：抛含 `password` 的 `InvalidFormatException`，不落成「数据损坏」

## 二、加密条目不在 offset 0（issue #98）

`aes-after-folder.zip`（349 B，密码 `offset-test`）用来回归「首个加密条目位于目录条目之后」。
ZIP 允许在首个加密条目之前放**未加密的目录条目**，此时加密条目的 `LocalHeaderOffset != 0`；
校验路径若固定按 offset 0 读数据区，会把目录条目的数据区当成 salt + verifier
→ 正确密码恒被判错（用户表现：包能打开、条目能列出、7-Zip 能解，MantisZip 永远说密码错）。

| 本地头 | 条目 | method | 加密 | 数据区起点 |
|---|---|---|---|---|
| @0 | `folder/` | 0（Store） | 否 | 37 |
| @37 | `folder/sample.txt` | 99（AES 标记） | 是（AES-256 / Deflate） | 95 |

包里只有一条真实文件 `folder/sample.txt`（5 B，内容 `test\n`），目录条目 `folder/` 大小为 0。
**必须传目录而不是单个文件才复现**：`7z a ... folder/sample.txt` 只写 1 个条目（offset 0），
反而是 MantisZip 自己的压缩路径（只收集文件路径、不写目录条目）也造不出这个形状。

### 生成命令

```powershell
New-Item -ItemType Directory folder | Out-Null
Set-Content -LiteralPath folder/sample.txt -Value 'test'
7z a -tzip -mem=AES256 -poffset-test aes-after-folder.zip folder
```

（7-Zip 26.02 实测产物 349 B，SHA-256 `9a8642241b2cb7042fd8530ce9e148a6471ffb0893230cc1189518de0e7a4791`。
字节细节由 7-Zip 版本决定，**换成新版本重新生成时前面的偏移表可能变化，须重新核对**，
所以另有 `VerifyAesPassword_AesEntryAfterDirectory_ReturnsTrue` 用 SharpZipLib 现场造包做不依赖外部工具的等价覆盖。）

## 回归用例

`tests/MantisZip.Tests/ZipWinZipAesTests.cs`、
`tests/MantisZip.Tests/Engines/ZipEngineWinZipAesTests.cs`、
`tests/MantisZip.UI.Avalonia.Tests/PasswordServiceWinZipAesTests.cs`。
