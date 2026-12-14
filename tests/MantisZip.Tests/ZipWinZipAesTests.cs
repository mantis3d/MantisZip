using System.IO.Compression;
using System.Text;
using ICSharpCode.SharpZipLib.Zip;
using MantisZip.Core.Utils;
using SharpCompress.Common;
using SharpCompress.Readers;
using Xunit;
using SysZipArchive = System.IO.Compression.ZipArchive;
using SysZipArchiveMode = System.IO.Compression.ZipArchiveMode;
using SharpZipArchive = SharpCompress.Archives.Zip.ZipArchive;

namespace MantisZip.Tests;

/// <summary>
/// WinZip AES 读取层（issue #91）的回归测试。
/// <para>
/// 背景：SharpCompress 0.50.4 的 <c>WinzipAesEncryptionData</c> 把密码写死成 <c>Encoding.UTF8</c>，
/// 中文 GBK 密码的 AES 包因此永远验不过 verifier（用户看到「密码错误」）。
/// 修复引入自研解密层：按 UTF-8 → 系统 ANSI → GBK → GB18030 逐个候选比对 2 字节 verifier，
/// 命中后再解密并校验 HMAC-SHA1（AE-2）或 CRC32（AE-1）。
/// </para>
/// <para>
/// 语料 <c>tests/corpus/winzip-aes/</c> 由 issue #91 的 pyzipper 脚本生成：
/// 两个包内容完全一致（单条目 <c>样本.txt</c>，33 字节），密码都是 <c>测试A123</c>，
/// 唯一区别是写入时的密码字节编码（GBK vs UTF-8）。
/// </para>
/// </summary>
public class ZipWinZipAesTests
{
    private const string Password = "测试A123";
    private const string EntryName = "样本.txt";
    private const string ExpectedContent = "MantisZip password encoding test\n";

    static ZipWinZipAesTests()
    {
        // 与 ZipEngine 静态构造器同一做法：未注册时 GetEncoding("gbk") 会抛 NotSupportedException
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    private static string GetRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "src")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException(
            $"无法定位仓库根（祖先目录链中未找到 'src'）。Base directory: {AppContext.BaseDirectory}");
    }

    private static string Fixture(string fileName)
        => Path.Combine(GetRepoRoot(), "tests", "corpus", "winzip-aes", fileName);

    /// <summary>用给定密码打开包并取出唯一条目（只借它拿 Key/IsEncrypted，AES 正文交给 ZipEntryAccess）。</summary>
    private static (Stream Package, SharpCompress.Archives.IArchive Archive, SharpCompress.Archives.IArchiveEntry Entry) OpenEntry(
        string archivePath, string? password)
    {
        var fs = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var archive = SharpZipArchive.OpenArchive(fs, new ReaderOptions { Password = password ?? string.Empty });
        var entry = archive.Entries.First(e => !e.IsDirectory);
        return (fs, archive, entry);
    }

    private static string ReadAll(Stream stream)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false));
        return reader.ReadToEnd();
    }

    // ── 端到端：两种密码字节编码都要能解开 ──────────────────────

    [Fact]
    public void OpenReadStream_Utf8EncodedPassword_DecryptsContent()
    {
        var path = Fixture("aes-utf8.zip");
        var (package, archive, entry) = OpenEntry(path, Password);
        using (package)
        using (archive)
        {
            using var stream = ZipEntryAccess.OpenReadStream(path, entry, Password);
            Assert.Equal(ExpectedContent, ReadAll(stream));
        }
    }

    /// <summary>
    /// issue #91 的主症状：GBK 密码的包在改动前被判「密码错误」。
    /// 该包只能靠 GBK 候选字节通过 verifier，证明候选编码探测生效。
    /// </summary>
    [Fact]
    public void OpenReadStream_GbkEncodedPassword_DecryptsContent()
    {
        var path = Fixture("aes-gbk.zip");
        var (package, archive, entry) = OpenEntry(path, Password);
        using (package)
        using (archive)
        {
            using var stream = ZipEntryAccess.OpenReadStream(path, entry, Password);
            Assert.Equal(ExpectedContent, ReadAll(stream));
        }
    }

    [Fact]
    public void WriteTo_GbkEncodedPassword_WritesExactContentAndReportsProgress()
    {
        var path = Fixture("aes-gbk.zip");
        var (package, archive, entry) = OpenEntry(path, Password);
        using (package)
        using (archive)
        {
            using var destination = new MemoryStream();
            long reported = -1;
            ZipEntryAccess.WriteTo(path, entry, destination, Password, written => reported = written);

            Assert.Equal(ExpectedContent, Encoding.UTF8.GetString(destination.ToArray()));
            // 进度回调收到的是累计已写字节数，最后一次必须等于文件长度
            Assert.Equal(destination.Length, reported);
        }
    }

    // ── 密码校验短路（密码框的第一个判定） ──────────────────────

    [Theory]
    [InlineData("aes-gbk.zip")]
    [InlineData("aes-utf8.zip")]
    public void VerifyAesPassword_CorrectPassword_ReturnsTrue(string fileName)
    {
        var path = Fixture(fileName);
        Assert.Equal(EntryName, ZipEntryAccess.FindAnyAesEntryName(path));
        Assert.True(ZipEntryAccess.VerifyAesPassword(path, EntryName, Password));
    }

    [Fact]
    public void VerifyAesPassword_WrongPassword_ReturnsFalse()
    {
        var path = Fixture("aes-gbk.zip");
        Assert.False(ZipEntryAccess.VerifyAesPassword(path, EntryName, "测试A124"));
        Assert.False(ZipEntryAccess.VerifyAesPassword(path, EntryName, "password"));
    }

    // ── 首个加密条目不在 offset 0（issue #98）────────────────────

    /// <summary>
    /// issue #98：ZIP 允许在首个加密条目之前放**未加密的目录条目**（7-Zip 收目录时就这么写）。
    /// 此时加密条目的 <c>LocalHeaderOffset</c> != 0，校验路径若固定按 offset 0 读数据区，
    /// 会把目录条目的数据区（或下一个 LFH 的字节）当成 salt + verifier，正确密码恒被判错。
    /// <para>
    /// 语料 <c>aes-after-folder.zip</c> 由 7-Zip 26.02 生成：`folder/`（method=0，未加密，
    /// 占 offset 0..37）+ `folder/sample.txt`（WinZip AES-256，LFH@37，数据区@95），密码 <c>offset-test</c>。
    /// 用真实外部工具产物而不是只靠 SharpZipLib 自造，避免"库和库自洽、真机包翻车"。
    /// </para>
    /// </summary>
    [Fact]
    public void VerifyAesPassword_FirstAesEntryAfterDirectory_ReturnsTrue()
    {
        const string password = "offset-test";
        const string entryName = "folder/sample.txt";
        var path = Fixture("aes-after-folder.zip");

        Assert.Equal(entryName, ZipEntryAccess.FindAnyAesEntryName(path));
        Assert.True(ZipEntryAccess.VerifyAesPassword(path, entryName, password));

        // 修复前必挂的对照：错密码必须仍是 false（防止"恒返回 true"式的假修复）
        Assert.False(ZipEntryAccess.VerifyAesPassword(path, entryName, "offset-tesX"));
    }

    /// <summary>
    /// 同一缺陷的引擎侧表现：密码正确时完整性检测与正文解压都必须通过。
    /// 校验（verifier）与解压（<c>OpenAesReadStream</c>）走的偏移逻辑不同，
    /// 只有两条都覆盖，"密码正确却解不出"才算真的修好。
    /// </summary>
    [Fact]
    public void OpenReadStream_FirstAesEntryAfterDirectory_DecryptsContent()
    {
        const string password = "offset-test";
        var path = Fixture("aes-after-folder.zip");

        var (package, archive, entry) = OpenEntry(path, password);
        using (package)
        using (archive)
        {
            using var stream = ZipEntryAccess.OpenReadStream(path, entry, password);
            Assert.Equal("test\n", ReadAll(stream));
        }
    }

    /// <summary>
    /// 与 7-Zip 语料等价的**自造**包：先写未加密目录条目，再写 AES-256 文件。
    /// 用来钉住"只要条目偏移非 0 就成立"，不依赖外部工具的产物细节。
    /// </summary>
    [Fact]
    public void VerifyAesPassword_AesEntryAfterDirectory_ReturnsTrue()
    {
        const string password = "offset-test";
        const string entryName = "folder/sample.txt";
        var path = Path.Combine(Path.GetTempPath(), $"MantisZip-AesOffset-{Guid.NewGuid():N}.zip");
        try
        {
            using (var zip = new ZipOutputStream(File.Create(path)) { UseZip64 = UseZip64.Off })
            {
                zip.PutNextEntry(new ZipEntry("folder/") { Size = 0 });
                zip.CloseEntry();
                zip.Password = password;
                zip.PutNextEntry(new ZipEntry(entryName) { AESKeySize = 256 });
                zip.Write("test\n"u8);
            }

            Assert.Equal(entryName, ZipEntryAccess.FindAnyAesEntryName(path));
            Assert.True(ZipEntryAccess.VerifyAesPassword(path, entryName, password));
            Assert.False(ZipEntryAccess.VerifyAesPassword(path, entryName, "offset-tesX"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// 损坏包不能被报成「密码错误」（AES 三态判定的核心）。
    /// <para>
    /// 做法：把加密条目的本地头签名（<c>PK\x03\x04</c>）抹掉 → <c>ReadDataStart</c> 抛
    /// <see cref="InvalidFormatException"/> → 旧实现 <c>catch { return false; }</c> 把它归成
    /// 「密码不对」，用户对着一个坏包反复重输密码永远打不开。三态版必须报
    /// <see cref="ZipEntryAccess.AesPasswordCheck.ArchiveDamaged"/>。
    /// </para>
    /// <para>
    /// 注意断言里同时钉「正确密码」：损坏与密码无关，换任何密码都该是 ArchiveDamaged；
    /// 若哪天有人把 ArchiveDamaged 又折回 Mismatch，这个用例两面都会红。
    /// </para>
    /// </summary>
    [Fact]
    public void CheckAesPassword_CorruptLocalHeader_ReturnsArchiveDamaged()
    {
        const string password = "offset-test";
        const string entryName = "folder/sample.txt";
        var path = Path.Combine(Path.GetTempPath(), $"MantisZip-AesCorrupt-{Guid.NewGuid():N}.zip");
        try
        {
            // 先造一个正常的「目录条目 + AES 文件条目」包
            using (var zip = new ZipOutputStream(File.Create(path)) { UseZip64 = UseZip64.Off })
            {
                zip.PutNextEntry(new ZipEntry("folder/") { Size = 0 });
                zip.CloseEntry();
                zip.Password = password;
                zip.PutNextEntry(new ZipEntry(entryName) { AESKeySize = 256 });
                zip.Write("test\n"u8);
            }

            // 基线：完好时必须是 Match / Mismatch，绝不能是 ArchiveDamaged
            Assert.Equal(
                ZipEntryAccess.AesPasswordCheck.Match,
                ZipEntryAccess.CheckAesPassword(path, entryName, password));
            Assert.Equal(
                ZipEntryAccess.AesPasswordCheck.Mismatch,
                ZipEntryAccess.CheckAesPassword(path, entryName, "offset-tesX"));

            // 破坏第 2 个 LFH 签名（= 加密文件条目自己的本地头），不动中央目录
            var bytes = File.ReadAllBytes(path);
            int firstLfh = IndexOfLfh(bytes, startIndex: 0);
            int secondLfh = IndexOfLfh(bytes, startIndex: firstLfh + 4);
            Assert.True(secondLfh > firstLfh, "语料里应当有两个本地头签名");
            bytes[secondLfh] = (byte)'X';
            File.WriteAllBytes(path, bytes);

            // 关键断言：正确密码 + 错密码都必须是「包损坏」，不是「密码错」
            Assert.Equal(
                ZipEntryAccess.AesPasswordCheck.ArchiveDamaged,
                ZipEntryAccess.CheckAesPassword(path, entryName, password));
            Assert.Equal(
                ZipEntryAccess.AesPasswordCheck.ArchiveDamaged,
                ZipEntryAccess.CheckAesPassword(path, entryName, "offset-tesX"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>找第 <paramref name="startIndex"/> 个 <c>PK\x03\x04</c> 的起始下标（找不到返回 -1）。</summary>
    private static int IndexOfLfh(byte[] bytes, int startIndex)
    {
        for (int i = startIndex; i + 4 <= bytes.Length; i++)
        {
            if (bytes[i] == 0x50 && bytes[i + 1] == 0x4B && bytes[i + 2] == 0x03 && bytes[i + 3] == 0x04)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// 错密码必须落成 SharpCompress 的「bad password」语义，
    /// 否则 UI 的密码启发式（<c>PasswordService.IsPasswordError</c> 找 "password"）认不出来，
    /// 会把「密码错」误报成「压缩包损坏」。
    /// </summary>
    [Fact]
    public void OpenReadStream_WrongPassword_ThrowsInvalidFormatWithPasswordSignal()
    {
        var path = Fixture("aes-gbk.zip");
        var (package, archive, entry) = OpenEntry(path, Password);
        using (package)
        using (archive)
        {
            var ex = Assert.Throws<InvalidFormatException>(
                () => ZipEntryAccess.OpenReadStream(path, entry, "测试A124"));
            Assert.Contains("password", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void OpenReadStream_EmptyPassword_FallsBackToOfficialPath()
    {
        var path = Fixture("aes-gbk.zip");
        var (package, archive, entry) = OpenEntry(path, null);
        using (package)
        using (archive)
        {
            // 无密码 → 不接管，交给 SharpCompress（它自己抛「密码错误」），
            // 保证既有「加密包未输密码」提示链路不变
            Assert.ThrowsAny<Exception>(() =>
            {
                using var stream = ZipEntryAccess.OpenReadStream(path, entry, null);
                stream.ReadByte();
            });
        }
    }

    [Fact]
    public void IsWinZipAesEntry_NonAesArchive_ReturnsFalse()
    {
        var dir = Path.Combine(Path.GetTempPath(), "MantisZipAesTest", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var plain = Path.Combine(dir, "plain.zip");
            using (var fs = File.Create(plain))
            using (var zip = new SysZipArchive(fs, SysZipArchiveMode.Create))
            {
                var e = zip.CreateEntry("a.txt");
                using var s = e.Open();
                s.WriteByte((byte)'x');
            }

            Assert.Null(ZipEntryAccess.FindAnyAesEntryName(plain));
            Assert.False(ZipEntryAccess.IsWinZipAesEntry(plain, "a.txt"));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* 清理失败不影响断言 */ }
        }
    }

    // ── 纯函数：候选密码字节 / 扩展字段解析 / 长度推导 ──────────

    [Fact]
    public void CandidatePasswordBytes_AsciiPassword_ReturnsSingleCandidate()
    {
        // ASCII 在 UTF-8 / GBK / 系统 ANSI 下字节完全相同 → 去重后只剩一个候选
        Assert.Single(ZipWinZipAes.CandidatePasswordBytes("abc123"));
    }

    [Fact]
    public void CandidatePasswordBytes_CjkPassword_CoversUtf8AndGbk()
    {
        var candidates = ZipWinZipAes.CandidatePasswordBytes(Password);
        var expected = new Dictionary<string, byte[]>
        {
            ["gbk"] = Encoding.GetEncoding(936).GetBytes(Password),
            // GB18030 对这几个汉字与 GBK 字面一致，会被去重；只要求两者至少各出现一次
        };

        Assert.True(candidates.Count >= 2, $"候选编码应覆盖 UTF-8 与 GBK，实际 {candidates.Count} 个");
        Assert.Contains(candidates, c => c.Bytes.SequenceEqual(Encoding.UTF8.GetBytes(Password)));
        Assert.Contains(candidates, c => c.Bytes.SequenceEqual(expected["gbk"]));
    }

    [Fact]
    public void TryReadExtraInfo_ParsesAesExtraField()
    {
        // 与语料一致：version=2 (AE-2), vendor="AE", strength=3 (AES-256), actualMethod=8 (Deflate)
        byte[] extra =
        [
            0x01, 0x99, 0x07, 0x00,       // id=0x9901, size=7
            0x02, 0x00,                   // version 2
            (byte)'A', (byte)'E',         // vendor
            0x03,                         // strength 3 = AES-256
            0x08, 0x00,                   // actual method 8 (Deflate)
        ];

        Assert.True(ZipWinZipAes.TryReadExtraInfo(extra, out var info));
        Assert.Equal(2, info.Version);
        Assert.Equal(3, info.Strength);
        Assert.Equal((ushort)8, info.ActualMethod);
    }

    [Fact]
    public void TryReadExtraInfo_MissingOrShortExtraField_ReturnsFalse()
    {
        Assert.False(ZipWinZipAes.TryReadExtraInfo(null, out _));
        Assert.False(ZipWinZipAes.TryReadExtraInfo([], out _));
        // 只有 4 字节头但没有 payload
        Assert.False(ZipWinZipAes.TryReadExtraInfo([0x01, 0x99, 0x07, 0x00], out _));
    }

    [Theory]
    [InlineData(1, 8, 16)]
    [InlineData(2, 12, 24)]
    [InlineData(3, 16, 32)]
    public void SaltAndKeyLength_MatchWinZipAesSpec(int strength, int expectedSalt, int expectedKey)
    {
        Assert.Equal(expectedSalt, ZipWinZipAes.SaltLength(strength));
        Assert.Equal(expectedKey, ZipWinZipAes.KeyLength(strength));
    }

    [Fact]
    public void SaltAndKeyLength_UnknownStrength_ReturnsZero()
    {
        // 0 = 非法强度，调用方据此回落到 SharpCompress（不会更差）
        Assert.Equal(0, ZipWinZipAes.SaltLength(0));
        Assert.Equal(0, ZipWinZipAes.KeyLength(4));
    }

    [Fact]
    public void Crc32_MatchesKnownVectors()
    {
        // 标准向量：CRC32("123456789") = 0xCBF43926
        Assert.Equal(0xCBF43926u, Crc32Of("123456789"u8));
        // 空输入 = 0，避免累加流初值写错时静默通过
        Assert.Equal(0u, Crc32Of([]));
    }

    private static uint Crc32Of(ReadOnlySpan<byte> data) => ZipWinZipAes.Crc32(0xFFFFFFFFu, data) ^ 0xFFFFFFFFu;
}
