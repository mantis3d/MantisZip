using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Engines;
using MantisZip.Core.Utils;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 7z SFX 配置段读取（issue #85）：覆盖层定位、定界串跨块、截断/无配置安全降级，
/// 以及 <see cref="ArchiveCommentReader.ReadComment(string, ArchiveFormat, string?, out bool)"/> 的内嵌注释优先 / SFX 兜底分流。
/// </summary>
public sealed class SfxConfigReaderTests : IDisposable
{
    private readonly string _dir;

    public SfxConfigReaderTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "MantisZip", "Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, recursive: true);
        }
        catch
        {
            // 临时目录清理由系统兜底
        }
    }

    [Fact]
    public void TryGetOverlayStart_ReturnsPeImageEnd()
    {
        // BuildPeStub 的镜像末尾 = 0x400 + rawSize
        const int rawSize = 8192;
        string path = Path.Combine(_dir, "stub.exe");
        File.WriteAllBytes(path, BuildPeStub(rawSize).Concat(Encoding.UTF8.GetBytes("overlay")).ToArray());

        Assert.True(SfxProbe.TryGetOverlayStart(path, out long overlayStart));
        Assert.Equal(0x400 + rawSize, overlayStart);
    }

    [Fact]
    public void TryGetOverlayStart_NonPe_ReturnsFalseAndZero()
    {
        string path = Path.Combine(_dir, "not-pe.zip");
        File.WriteAllBytes(path, BuildZip(("a.txt", "hello"), null));

        Assert.False(SfxProbe.TryGetOverlayStart(path, out long overlayStart));
        Assert.Equal(0, overlayStart);
        Assert.Null(SfxConfigReader.TryReadConfig(path));
    }

    [Fact]
    public void TryReadConfig_ReadsUtf8ConfigBetweenMarkers_AndTrimsBom()
    {
        if (TryBuild7zBytes() is not { } payload) return;
        string configBody = ";!@Install@!UTF-8!\r\nTitle=\"MantisZip 自解压测试\"\r\nRunProgram=\"app.exe /S\"\r\n!@InstallEnd@!";
        string path = Path.Combine(_dir, "with-config.exe");
        File.WriteAllBytes(path, BuildPeSfxWithOverlay(payload, configBody));

        var result = SfxConfigReader.TryReadConfig(path);

        Assert.NotNull(result);
        Assert.Contains("RunProgram=\"app.exe /S\"", result);
        Assert.StartsWith(";!@Install@!UTF-8!", result);
        Assert.EndsWith("!@InstallEnd@!", result);
    }

    [Fact]
    public void TryReadConfig_MarkerAcrossChunkBoundary_IsFound()
    {
        // 把起始定界串推到 64KB 扫描块边界处，验证分块重叠逻辑不会漏字
        int stubLen = 0x400 + 4096;
        string startMarker = ";!@Install@!UTF-8!";
        int padLen = 65536 - 5 - stubLen; // 让 startMarker 跨过 65536 偏移
        byte[] prefix = new byte[stubLen + padLen];
        Array.Copy(BuildPeStub(4096), prefix, stubLen);
        Array.Fill(prefix, (byte)'x', stubLen, padLen);

        string config = startMarker + "\nTitle=\"boundary\"\n!@InstallEnd@!";
        byte[] configBytes = Encoding.UTF8.GetBytes(config);
        string path = Path.Combine(_dir, "cross-chunk.exe");
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        {
            fs.Write(prefix);
            fs.Write(configBytes);
        }

        var result = SfxConfigReader.TryReadConfig(path);

        Assert.NotNull(result);
        Assert.Contains("Title=\"boundary\"", result);
    }

    [Fact]
    public void TryReadConfig_MissingEndMarkerOrMissingStartMarker_ReturnsNull()
    {
        byte[] payload = TryBuild7zBytes() ?? BuildZip(("dummy.txt", "fallback payload"), null);
        string noEnd = Path.Combine(_dir, "no-end.exe");
        File.WriteAllBytes(noEnd, BuildPeSfxWithOverlay(payload, ";!@Install@!UTF-8!\nRunProgram=\"a.exe\""));
        Assert.Null(SfxConfigReader.TryReadConfig(noEnd));

        string noStart = Path.Combine(_dir, "no-start.exe");
        File.WriteAllBytes(noStart, BuildPeSfxWithOverlay(payload, ";!@Install@!ANSI!\nRunProgram=\"a.exe\"\n!@InstallEnd@!"));
        Assert.Null(SfxConfigReader.TryReadConfig(noStart));
    }

    [Fact]
    public void ArchiveCommentReader_SevenZipSfxWithoutEmbeddedComment_FallsBackToSfxConfig()
    {
        if (TryBuild7zBytes() is not { } payload) return;
        string config = ";!@Install@!UTF-8!\nTitle=\"7z SFX\"\nRunProgram=\"setup.exe\"\n!@InstallEnd@!";
        string path = Path.Combine(_dir, "7z-sfx.exe");
        File.WriteAllBytes(path, BuildPeSfxWithOverlay(payload, config));

        string? comment = ArchiveCommentReader.ReadComment(path, ArchiveFormat.SevenZip, password: null, out bool isSfxConfig);

        Assert.NotNull(comment);
        Assert.True(isSfxConfig);
        Assert.Contains("RunProgram=\"setup.exe\"", comment);
    }

    [Fact]
    public void ArchiveCommentReader_ZipWithEmbeddedComment_PrefersEmbeddedOverOverlay()
    {
        string path = Path.Combine(_dir, "zip-with-comment.exe");
        byte[] zipBytes = BuildZip(("readme.txt", "hi"), "内嵌 ZIP 注释");
        string sfxConfig = ";!@Install@!UTF-8!\nRunProgram=\"evil.exe\"\n!@InstallEnd@!";
        File.WriteAllBytes(path, BuildPeStub(4096).Concat(Encoding.UTF8.GetBytes(sfxConfig)).Concat(zipBytes).ToArray());

        string? comment = ArchiveCommentReader.ReadComment(path, ArchiveFormat.Zip, password: null, out bool isSfxConfig);

        Assert.Equal("内嵌 ZIP 注释", comment);
        Assert.False(isSfxConfig);
    }

    [Fact]
    public void ArchiveCommentReader_ZipSfxWithoutEmbeddedComment_ExposesSfxConfigAsZipFallback()
    {
        string path = Path.Combine(_dir, "zip-sfx-config.exe");
        byte[] zipBytes = BuildZip(("readme.txt", "hi"), comment: null);
        string sfxConfig = ";!@Install@!UTF-8!\nTitle=\"ZipSfx\"\n!@InstallEnd@!";
        File.WriteAllBytes(path, BuildPeStub(4096).Concat(Encoding.UTF8.GetBytes(sfxConfig)).Concat(zipBytes).ToArray());

        string? comment = ArchiveCommentReader.ReadComment(path, ArchiveFormat.Zip, password: null, out bool isSfxConfig);

        Assert.NotNull(comment);
        Assert.True(isSfxConfig);
        Assert.Contains("ZipSfx", comment);
    }

    // ──────────────────────────────────────────────
    // 夹具构造
    // ──────────────────────────────────────────────

    private byte[]? TryBuild7zBytes()
    {
        if (!File.Exists(SevenZipEngine.SevenZipDllPath))
            return null; // 环境无 7z.dll 时跳过依赖 7z 包列表的断言

        string tempFile = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".txt");
        string sevenZipPath = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".7z");
        File.WriteAllText(tempFile, "payload content for seven zip");
        try
        {
            new SevenZipEngine().CompressAsync([tempFile], sevenZipPath,
                new ArchiveOptions { PreserveDirectoryRoot = false }).GetAwaiter().GetResult();
            return File.ReadAllBytes(sevenZipPath);
        }
        catch
        {
            return null;
        }
        finally
        {
            try { File.Delete(tempFile); } catch { }
            try { File.Delete(sevenZipPath); } catch { }
        }
    }

    private static byte[] BuildZip((string name, string content) entry, string? comment)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var e = zip.CreateEntry(entry.name);
            using var w = new StreamWriter(e.Open(), Encoding.UTF8);
            w.Write(entry.content);
        }
        byte[] bytes = ms.ToArray();
        if (string.IsNullOrEmpty(comment))
            return bytes;

        byte[] commentBytes = Encoding.UTF8.GetBytes(comment);
        int eocd = -1;
        for (int i = bytes.Length - 22; i >= Math.Max(0, bytes.Length - 4096); i--)
        {
            if (bytes[i] == 0x50 && bytes[i + 1] == 0x4B && bytes[i + 2] == 0x05 && bytes[i + 3] == 0x06)
            {
                eocd = i;
                break;
            }
        }
        Assert.True(eocd >= 0);
        bytes[eocd + 20] = (byte)(commentBytes.Length & 0xFF);
        bytes[eocd + 21] = (byte)((commentBytes.Length >> 8) & 0xFF);
        return bytes.Concat(commentBytes).ToArray();
    }

    private static byte[] BuildPeStub(int rawSize)
    {
        var stub = new byte[0x400 + rawSize];
        stub[0] = 0x4D;
        stub[1] = 0x5A;
        stub[2] = 0x90;
        WriteInt32(stub, 0x3C, 0x80);
        stub[0x80] = 0x50;
        stub[0x81] = 0x45;
        const int coff = 0x84;
        WriteInt32(stub, coff + 2, 1);
        WriteInt32(stub, coff + 16, 0xE0);
        int section = coff + 20 + 0xE0;
        WriteInt32(stub, section + 16, rawSize);
        WriteInt32(stub, section + 20, 0x400);
        return stub;
    }

    private static byte[] BuildPeSfxWithOverlay(byte[] payload, string sfxConfig)
    {
        byte[] stub = BuildPeStub(4096);
        byte[] cfg = Encoding.UTF8.GetBytes(sfxConfig);
        byte[] result = new byte[stub.Length + cfg.Length + payload.Length];
        Buffer.BlockCopy(stub, 0, result, 0, stub.Length);
        Buffer.BlockCopy(cfg, 0, result, stub.Length, cfg.Length);
        Buffer.BlockCopy(payload, 0, result, stub.Length + cfg.Length, payload.Length);
        return result;
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value & 0xFF);
        buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
        buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
    }
}
