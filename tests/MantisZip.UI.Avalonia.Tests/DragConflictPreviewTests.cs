using System;
using System.Collections.Generic;
using System.Linq;
using MantisZip.Core.Abstractions;
using MantisZip.Core.Utils;
using MantisZip.UI.Avalonia.Services;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 拖拽覆盖层「一层冲突预览」纯逻辑回归。
/// <para>
/// 锁的是 <see cref="DragConflictPreview"/> 的顶层项解析、一层冲突判定、
/// AlwaysWrap 单顶层的第二层展开，以及 <see cref="DragZoneCatalog"/> 的
/// 按结果去重（currentFolder 为空去扁平格 / 与默认相同标记）。
/// </para>
/// </summary>
public class DragConflictPreviewTests
{
    private const string ArchivePath = @"D:\downloads\photos.zip";

    private static ArchiveItem File(string fullPath) => new()
    {
        Name = fullPath,
        FullPath = fullPath,
        DisplayName = fullPath,
        IsDirectory = false,
        Size = 1,
    };

    private static ArchiveItem Dir(string fullPath) => new()
    {
        Name = fullPath,
        FullPath = fullPath,
        DisplayName = fullPath,
        IsDirectory = true,
    };

    /// <summary>有唯一根的包：photos/a.jpg + photos/b.jpg。</summary>
    private static List<ArchiveItem> SingleRootEntries() =>
    [
        Dir("photos"),
        File("photos/a.jpg"),
        File("photos/b.jpg"),
    ];

    /// <summary>散装包：a.jpg + notes/b.txt 直接躺在根下。</summary>
    private static List<ArchiveItem> LooseEntries() =>
    [
        File("a.jpg"),
        File("notes/b.txt"),
    ];

    private static HashSet<string> Existing(params string[] names) =>
        new(names, StringComparer.OrdinalIgnoreCase);

    // ── 顶层项解析 ──

    [Fact]
    public void ResolveTopLevels_LooseEntriesAtRoot_ReturnsIndividualTopLevels()
    {
        var tops = DragConflictPreview.ResolveTopLevels(
            LooseEntries(), currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.Original, ArchivePath);

        Assert.Equal(["a.jpg", "notes"], tops);
    }

    [Fact]
    public void ResolveTopLevels_CurrentFolderNonEmpty_TrimmedWhenNotPreserving()
    {
        var entries = new List<ArchiveItem>
        {
            File("docs/sub/a.txt"),
            File("docs/b.txt"),
        };

        var trimmed = DragConflictPreview.ResolveTopLevels(
            entries, currentFolder: "docs", preserveFullPath: false,
            RootDirectoryMode.Original, ArchivePath);
        Assert.Equal(["b.txt", "sub"], trimmed);

        var preserved = DragConflictPreview.ResolveTopLevels(
            entries, currentFolder: "docs", preserveFullPath: true,
            RootDirectoryMode.Original, ArchivePath);
        Assert.Equal(["docs"], preserved);
    }

    [Fact]
    public void ResolveTopLevels_SmartStrip_RemovesSingleRoot()
    {
        var tops = DragConflictPreview.ResolveTopLevels(
            SingleRootEntries(), currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.SmartStrip, ArchivePath);

        Assert.Equal(["a.jpg", "b.jpg"], tops);
    }

    [Fact]
    public void ResolveTopLevels_AlwaysWrap_ProducesSingleArchiveNameTopLevel()
    {
        var tops = DragConflictPreview.ResolveTopLevels(
            SingleRootEntries(), currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.AlwaysWrap, ArchivePath);

        var only = Assert.Single(tops);
        Assert.Equal("photos", only);
    }

    [Fact]
    public void ResolveTopLevelInfos_MarksTopLevelDirectories()
    {
        var infos = DragConflictPreview.ResolveTopLevelInfos(
            LooseEntries(), currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.Original, ArchivePath);

        Assert.Contains(("a.jpg", false), infos);
        Assert.Contains(("notes", true), infos);
    }

    [Fact]
    public void ResolveTopLevels_CaseInsensitiveDuplicateTopLevel_IsDeduped()
    {
        var entries = new List<ArchiveItem>
        {
            File("Docs/a.txt"),
            File("docs/b.txt"),
        };

        var tops = DragConflictPreview.ResolveTopLevels(
            entries, currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.Original, ArchivePath);

        Assert.Single(tops);
    }

    [Fact]
    public void ResolveTopLevels_EmptyEntries_ReturnsEmpty()
    {
        var tops = DragConflictPreview.ResolveTopLevels(
            [], currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.Original, ArchivePath);

        Assert.Empty(tops);
    }

    // ── 一层冲突判定 ──

    [Fact]
    public void Compare_NoTopLevelExists_HasNoConflict()
    {
        var result = DragConflictPreview.Compare(["a.jpg", "notes"], Existing("other", "readme.md"));

        Assert.False(result.HasConflict);
        Assert.Empty(result.ConflictedTopLevels);
    }

    [Fact]
    public void Compare_TopLevelExists_ReportsConflict()
    {
        var result = DragConflictPreview.Compare(["a.jpg", "notes"], Existing("A.JPG", "other"));

        Assert.True(result.HasConflict);
        Assert.Equal(["a.jpg"], result.ConflictedTopLevels);
    }

    [Fact]
    public void Compare_EmptyExistingDirectory_HasNoConflict()
    {
        var result = DragConflictPreview.Compare(["a.jpg"], Existing());

        Assert.False(result.HasConflict);
        Assert.Empty(result.ConflictedTopLevels);
    }

    [Fact]
    public void Compare_EmptyTopLevels_HasNoConflict()
    {
        var result = DragConflictPreview.Compare([], Existing("a.jpg", "notes"));

        Assert.False(result.HasConflict);
        Assert.Empty(result.ConflictedTopLevels);
    }

    // ── AlwaysWrap 单顶层的第二层 ──

    [Fact]
    public void ResolveSecondLevelInfos_ReturnsChildrenUnderWrappedRoot()
    {
        var second = DragConflictPreview.ResolveSecondLevelInfos(
            LooseEntries(), currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.AlwaysWrap, ArchivePath, rootName: "photos");

        Assert.Contains(("a.jpg", false), second);
        Assert.Contains(("notes", true), second);
    }

    [Fact]
    public void ResolveSecondLevelInfos_RootNotMatched_ReturnsEmpty()
    {
        var second = DragConflictPreview.ResolveSecondLevelInfos(
            LooseEntries(), currentFolder: "", preserveFullPath: true,
            RootDirectoryMode.AlwaysWrap, ArchivePath, rootName: "missing");

        Assert.Empty(second);
    }

    // ── 按结果去重（与默认相同） ──

    [Fact]
    public void AreSameTopLevelSet_IgnoresOrderAndCase()
    {
        Assert.True(DragConflictPreview.AreSameTopLevelSet(["a.jpg", "notes"], ["NOTES", "A.JPG"]));
        Assert.False(DragConflictPreview.AreSameTopLevelSet(["a.jpg"], ["a.jpg", "notes"]));
        Assert.False(DragConflictPreview.AreSameTopLevelSet(["a.jpg"], ["b.jpg"]));
    }

    // ── 投放区清单（DragZoneCatalog） ──

    [Fact]
    public void Build_CurrentFolderEmpty_OmitsFlatZone()
    {
        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: true,
            defaultRootMode: RootDirectoryMode.SmartWrap,
            currentFolder: "",
            LooseEntries(), ArchivePath);

        Assert.Equal(3, zones.Count);
        Assert.Equal(LocalizationManager.T("Settings_Extract_PreserveFullPath"), zones[0].Title);
        Assert.Equal(LocalizationManager.T("DragZone_AlwaysWrap"), zones[1].Title);
        Assert.Equal(LocalizationManager.T("DragZone_OpenDialog"), zones[2].Title);
        Assert.True(zones[2].IsAction);
    }

    [Fact]
    public void Build_CurrentFolderNonEmpty_IncludesFlatZone()
    {
        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: true,
            defaultRootMode: RootDirectoryMode.SmartWrap,
            currentFolder: "docs",
            LooseEntries(), ArchivePath);

        Assert.Equal(4, zones.Count);
        Assert.Equal(LocalizationManager.T("DragZone_Flat"), zones[1].Title);
        Assert.False(zones[1].PreserveFullPath);
        Assert.Equal(RootDirectoryMode.Original, zones[1].RootMode);
        Assert.Equal(RootDirectoryMode.Original, zones[0].RootMode);
    }

    [Fact]
    public void Build_ZoneWithSameTopLevelsAsDefault_IsMarkedSameAsDefault()
    {
        // defaultPreserveFullPath=false + defaultRootMode=Original + currentFolder 为空
        // ⇒ 保留完整路径格与默认结果相同
        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: false,
            defaultRootMode: RootDirectoryMode.Original,
            currentFolder: "",
            LooseEntries(), ArchivePath);

        var preserveZone = zones[0];
        Assert.False(preserveZone.IsDefault);
        Assert.True(preserveZone.SameAsDefault);

        var alwaysWrapZone = zones[1];
        Assert.False(alwaysWrapZone.IsDefault);
        Assert.False(alwaysWrapZone.SameAsDefault);
    }

    [Theory]
    [InlineData(RootDirectoryMode.Original)]
    [InlineData(RootDirectoryMode.SmartWrap)]
    [InlineData(RootDirectoryMode.SmartStrip)]
    [InlineData(RootDirectoryMode.AlwaysWrap)]
    public void Build_PreserveAndFlatZones_IgnoreDefaultRootMode(RootDirectoryMode defaultRootMode)
    {
        var expanded = new List<ArchiveItem>
        {
            File("docs/a.txt"),
            File("docs/inner/b.txt"),
        };

        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: false,
            defaultRootMode: defaultRootMode,
            currentFolder: "docs",
            expanded,
            ArchivePath);

        var preserve = zones[0];
        Assert.True(preserve.PreserveFullPath);
        Assert.Equal(RootDirectoryMode.Original, preserve.RootMode);
        Assert.Equal(["docs"], DragConflictPreview.ResolveTopLevels(
            expanded, "docs", preserve.PreserveFullPath, preserve.RootMode, ArchivePath));

        var flat = zones[1];
        Assert.False(flat.PreserveFullPath);
        Assert.Equal(RootDirectoryMode.Original, flat.RootMode);
        Assert.Equal(["a.txt", "inner"], DragConflictPreview.ResolveTopLevels(
            expanded, "docs", flat.PreserveFullPath, flat.RootMode, ArchivePath));
    }

    [Fact]
    public void BuildCells_SameAsDefaultZone_DoesNotAppendSuffixToTitle()
    {
        var expanded = LooseEntries();
        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: false,
            defaultRootMode: RootDirectoryMode.Original,
            currentFolder: "",
            expanded,
            ArchivePath);
        Assert.True(zones[0].SameAsDefault);

        var cells = OverlayController.BuildCells(
            zones, OverlayTier.Normal, targetValid: true, displayPath: @"D:\out",
            expanded: expanded, currentFolder: "", archivePath: ArchivePath);

        Assert.Equal(LocalizationManager.T("Settings_Extract_PreserveFullPath"), cells[0].Title);
        Assert.DoesNotContain("·", cells[0].Title);
        Assert.NotNull(cells[0].Detail);
    }

    [Fact]
    public void BuildMinimal_ReturnsDefaultAndActionZones()
    {
        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: true,
            defaultRootMode: RootDirectoryMode.SmartWrap,
            currentFolder: "docs",
            LooseEntries(), ArchivePath);

        var minimal = DragZoneCatalog.BuildMinimal(
            zones, defaultPreserveFullPath: true, defaultRootMode: RootDirectoryMode.SmartWrap);

        Assert.Equal(2, minimal.Count);
        Assert.Equal(LocalizationManager.T("DragZone_Default"), minimal[0].Title);
        Assert.True(minimal[0].IsDefault);
        Assert.False(minimal[0].IsAction);
        Assert.True(minimal[0].PreserveFullPath);
        Assert.Equal(RootDirectoryMode.SmartWrap, minimal[0].RootMode);

        Assert.Equal(LocalizationManager.T("DragZone_OpenDialog"), minimal[1].Title);
        Assert.True(minimal[1].IsAction);
    }

    [Fact]
    public void Build_SingleSelectedDirectory_AddsStripRootZoneForThatDirectory()
    {
        // 2026-12-24：拖单个目录时要有「去根」格；剥的是选中目录自身这一层，
        // 即使在子目录里浏览（currentFolder = docs、选中 docs/sub）也要得到 a.txt / inner，而不是仍留 sub。
        var selected = new List<ArchiveItem> { Dir("docs/sub") };
        var expanded = new List<ArchiveItem> { File("docs/sub/a.txt"), File("docs/sub/inner/b.txt") };

        var zones = DragZoneCatalog.Build(
            defaultPreserveFullPath: false,
            defaultRootMode: RootDirectoryMode.SmartWrap,
            currentFolder: "docs",
            expanded,
            ArchivePath,
            selected);

        var stripZones = zones.Where(z => z.StripRoot != null).ToList();
        var strip = Assert.Single(stripZones);
        Assert.Equal(LocalizationManager.T("DragZone_StripRoot"), strip.Title);
        Assert.Equal("docs/sub", strip.StripRoot);
        Assert.False(strip.IsAction);
        Assert.False(strip.IsDefault);

        var top = DragConflictPreview.ResolveTopLevels(
            expanded, "docs", strip.PreserveFullPath, strip.RootMode, ArchivePath, strip.StripRoot);
        Assert.Equal(["a.txt", "inner"], top);
    }

    [Fact]
    public void Build_NotExactlyOneSelectedDirectory_OmitsStripRootZone()
    {
        var expanded = new List<ArchiveItem> { File("docs/sub/a.txt") };
        IReadOnlyList<ArchiveItem>?[] cases =
        [
            null,
            Array.Empty<ArchiveItem>(),
            new[] { File("docs/sub/a.txt") },
            new[] { Dir("docs"), Dir("docs/sub") },
            new[] { Dir("docs/sub"), File("docs/sub/a.txt") },
        ];

        foreach (var selected in cases)
        {
            var zones = DragZoneCatalog.Build(
                false, RootDirectoryMode.SmartWrap, "docs", expanded, ArchivePath, selected);
            Assert.DoesNotContain(zones, z => z.StripRoot != null);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResolveTopLevels_OverrideStripRoot_StripsSelectedDirectorySelf(bool preserveFullPath)
    {
        var entries = new List<ArchiveItem>
        {
            File("docs/sub/a.txt"),
            File("docs/sub/inner/b.txt"),
        };

        var tops = DragConflictPreview.ResolveTopLevels(
            entries, currentFolder: "docs", preserveFullPath,
            RootDirectoryMode.SmartWrap, ArchivePath, overrideStripRoot: "docs/sub");

        Assert.Equal(["a.txt", "inner"], tops);
    }

    [Fact]
    public void ExtractRootPlan_OverrideStripRoot_TakesPrecedenceOverMode()
    {
        var entries = new List<ArchiveItem> { File("docs/sub/a.txt") };

        var (strip, add) = ExtractRootPlan.Resolve(
            RootDirectoryMode.AlwaysWrap, entries, ArchivePath, "docs/sub");
        Assert.Equal("docs/sub", strip);
        Assert.Null(add);

        var (stripOriginal, addOriginal) = ExtractRootPlan.Resolve(
            RootDirectoryMode.Original, entries, ArchivePath, "docs/sub");
        Assert.Equal("docs/sub", stripOriginal);
        Assert.Null(addOriginal);
    }

    [Fact]
    public void BuildMinimal_SingleDirectorySelection_IncludesStripRootZone()
    {
        var selected = new List<ArchiveItem> { Dir("photos") };
        var expanded = new List<ArchiveItem> { File("photos/a.jpg") };
        var zones = DragZoneCatalog.Build(
            false, RootDirectoryMode.SmartWrap, "", expanded, ArchivePath, selected);

        var minimal = DragZoneCatalog.BuildMinimal(zones, false, RootDirectoryMode.SmartWrap);

        Assert.Equal(3, minimal.Count);
        Assert.Equal(LocalizationManager.T("DragZone_Default"), minimal[0].Title);
        Assert.Equal("photos", minimal[1].StripRoot);
        Assert.True(minimal[2].IsAction);
    }
}
