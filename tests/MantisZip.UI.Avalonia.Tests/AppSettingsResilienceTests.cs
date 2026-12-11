using System.Text.Json;
using MantisZip.Core.Models;
using MantisZip.UI.Avalonia.Models;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 设置文件的损坏兜底与落盘加固（issue #64 复盘）：
/// 读不出来时必须留证 + 尝试 settings.json.bak + 回落默认值，不允许再静默吞成默认值；
/// 保存时必须「先写临时文件再替换」并保留上一版 <c>.bak</c>。
/// 用 <see cref="AppSettings.TryReadSettings"/> / <see cref="AppSettings.LoadCore"/> /
/// <see cref="AppSettings.SaveTo"/> 这些内层入口，避免动到真实用户设置目录。
/// </summary>
public sealed class AppSettingsResilienceTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "MantisZipSettingsTests", Guid.NewGuid().ToString("N"));

    public AppSettingsResilienceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录删不掉不影响断言结果
        }
        catch (UnauthorizedAccessException)
        {
            // 同上
        }
    }

    private string SettingsPath => Path.Combine(_dir, "settings.json");

    private string BackupPath => SettingsPath + ".bak";

    [Fact]
    public void TryReadSettings_ValidJson_AppliesLegacyModeMigration()
    {
        // 3 = AdaptiveCompressionMode.MultiThreaded（旧版枚举写法）
        File.WriteAllText(SettingsPath, """{"AdaptiveCompressionMode":3,"DefaultLevel":7}""");

        Assert.True(AppSettings.TryReadSettings(SettingsPath, out var settings, out var error), error);
        Assert.Null(error);
        Assert.Equal(7, settings.DefaultLevel);
        Assert.True(settings.MultiThreadedCompression);
        // 迁移完成后旧枚举必须归零，否则下次保存又会被判成「待迁移」
#pragma warning disable CS0618 // 旧字段仍需被读/断言，故此处显式使用废弃枚举
        Assert.Equal(AdaptiveCompressionMode.Disabled, settings.AdaptiveCompressionMode);
#pragma warning restore CS0618
        Assert.NotEmpty(settings.AdaptiveOverrides);
    }

    [Fact]
    public void TryReadSettings_BrokenJson_ReturnsFalseWithError()
    {
        File.WriteAllText(SettingsPath, "{ \"DefaultLevel\": 7,  << 半截文件");

        Assert.False(AppSettings.TryReadSettings(SettingsPath, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void QuarantineBrokenFile_RenamesWithBadSuffixAndKeepsContent()
    {
        const string broken = "{ broken";
        File.WriteAllText(SettingsPath, broken);

        var quarantined = AppSettings.QuarantineBrokenFile(SettingsPath);

        Assert.NotNull(quarantined);
        Assert.Contains(".bad-", quarantined);
        Assert.False(File.Exists(SettingsPath));
        Assert.Equal(broken, File.ReadAllText(Path.Combine(_dir, quarantined!)));
    }

    [Fact]
    public void LoadCore_BrokenMainWithGoodBackup_RecoversFromBackup()
    {
        File.WriteAllText(SettingsPath, "{ broken");
        File.WriteAllText(BackupPath, """{"DefaultLevel":3}""");

        var (settings, cacheable) = AppSettings.LoadCore(SettingsPath);

        Assert.Equal(3, settings.DefaultLevel);
        // 从备份恢复属降级路径：不缓存，下次 Load 重新读盘
        Assert.False(cacheable);
        // 坏文件被改名留证，备份文件保持原样可继续用
        Assert.True(File.Exists(BackupPath));
        Assert.NotEmpty(Directory.GetFiles(_dir, "settings.json.bad-*"));
    }

    [Fact]
    public void LoadCore_BrokenMainWithoutBackup_FallsBackToDefaults()
    {
        File.WriteAllText(SettingsPath, "{ broken");

        var (settings, cacheable) = AppSettings.LoadCore(SettingsPath);

        Assert.False(cacheable);
        Assert.Equal(new AppSettings().DefaultLevel, settings.DefaultLevel);
        // 主文件与备份都读不出来 ⇒ 用户手上没有设置，等同首装：出厂默认模板与预设
        // 必须一起回来（裸 new AppSettings() 会让模板、预设全空，与全新安装不一致）
        Assert.Equal("{name:auto}", settings.FileNameTemplateDialog);
        Assert.Equal(2, settings.FileNameTemplatePresets.Count);
        Assert.NotEmpty(Directory.GetFiles(_dir, "settings.json.bad-*"));
    }

    [Fact]
    public void LoadCore_MissingFile_ReturnsCacheableDefaults()
    {
        var (settings, cacheable) = AppSettings.LoadCore(SettingsPath);

        Assert.True(cacheable);
        Assert.Equal(new AppSettings().DefaultLevel, settings.DefaultLevel);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void SaveTo_IsAtomicAndKeepsPreviousVersionAsBackup()
    {
        var first = new AppSettings { DefaultLevel = 4 };
        Assert.True(first.SaveTo(SettingsPath));
        Assert.False(File.Exists(SettingsPath + ".tmp"));

        var second = new AppSettings { DefaultLevel = 9 };
        Assert.True(second.SaveTo(SettingsPath));
        Assert.False(File.Exists(SettingsPath + ".tmp"));

        Assert.Equal(9, ReadDefaultLevel(SettingsPath));
        Assert.Equal(4, ReadDefaultLevel(BackupPath));
    }

    [Fact]
    public void SaveTo_AfterBrokenLoad_DoesNotOverwriteBackupWithBrokenFile()
    {
        // 主文件坏掉 → LoadCore 把它改名留证；此时保存不应把「坏文件」当成上一版备份
        File.WriteAllText(SettingsPath, "{ broken");
        _ = AppSettings.LoadCore(SettingsPath);

        Assert.True(new AppSettings { DefaultLevel = 6 }.SaveTo(SettingsPath));

        Assert.Equal(6, ReadDefaultLevel(SettingsPath));
        Assert.False(File.Exists(BackupPath));
    }

    // ════════════════════════════════════════════════════════════════
    //  根目录名默认值迁移（0.5.8 的 {parent} 默认只对新装生效）
    // ════════════════════════════════════════════════════════════════

    [Fact]
    public void LoadCore_LegacyEmptyRootName_IsMigratedToParentPlaceholder()
    {
        // 0.5.8 之前写盘的设置里 CompressRootName 是空串（当时出厂值就是空）。
        // 界面从 0.5.8 起写着「默认 {parent}」，不迁移就会出现文字说 A、实际按 B 跑。
        File.WriteAllText(SettingsPath, """
            { "CompressRootName": "", "DefaultLevel": 5 }
            """);

        var (settings, _) = AppSettings.LoadCore(SettingsPath);

        Assert.Equal("{parent}", settings.CompressRootName);
    }

    [Fact]
    public void LoadCore_MissingRootNameKey_IsMigratedToParentPlaceholder()
    {
        // 更老的设置文件里可能连这个键都没有（反序列化保留字段初值，但仍应推进版本号）
        File.WriteAllText(SettingsPath, """{ "DefaultLevel": 5 }""");

        var (settings, _) = AppSettings.LoadCore(SettingsPath);

        Assert.Equal("{parent}", settings.CompressRootName);
        Assert.Equal(1, settings.CompressRootNameDefaultsVersion);
    }

    [Fact]
    public void LoadCore_CustomRootName_IsPreservedByMigration()
    {
        // 迁移只补空串：用户填过的东西是他自己的选择，不能被出厂默认覆盖
        File.WriteAllText(SettingsPath, """
            { "CompressRootName": "{name}_{date}", "DefaultLevel": 5 }
            """);

        var (settings, _) = AppSettings.LoadCore(SettingsPath);

        Assert.Equal("{name}_{date}", settings.CompressRootName);
    }

    [Fact]
    public void LoadCore_DeliberatelyClearedRootNameAfterMigration_StaysEmpty()
    {
        // 「主动清空 = 用压缩包文件名」是既有语义。迁移过的文件版本号已是 1，
        // 用户之后清空必须继续生效，不能被下次启动补回 {parent}。
        File.WriteAllText(SettingsPath, """
            { "CompressRootName": "photos", "DefaultLevel": 5 }
            """);
        var (migrated, _) = AppSettings.LoadCore(SettingsPath);
        Assert.Equal("photos", migrated.CompressRootName);
        Assert.Equal(1, migrated.CompressRootNameDefaultsVersion);

        // 模拟用户在设置页清空后落盘
        migrated.CompressRootName = "";
        Assert.True(migrated.SaveTo(SettingsPath));

        var (reloaded, _) = AppSettings.LoadCore(SettingsPath);

        Assert.Equal("", reloaded.CompressRootName);
    }

    [Fact]
    public void MigrateCompressRootNameDefaults_IsIdempotentForVersionOne()
    {
        // 版本号一旦推进，再跑一次迁移不能把用户清空过的值补回去
        var settings = new AppSettings { CompressRootName = "", CompressRootNameDefaultsVersion = 1 };

        AppSettings.MigrateCompressRootNameDefaults(settings);

        Assert.Equal("", settings.CompressRootName);
        Assert.Equal(1, settings.CompressRootNameDefaultsVersion);
    }

    private static int ReadDefaultLevel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty(nameof(AppSettings.DefaultLevel)).GetInt32();
    }
}
