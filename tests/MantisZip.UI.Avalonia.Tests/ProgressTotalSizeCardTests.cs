using System.ComponentModel;
using Avalonia.Headless.XUnit;
using MantisZip.Core.Abstractions;
using MantisZip.UI.Avalonia.Models;
using MantisZip.UI.Avalonia.ViewModels;
using Xunit;

namespace MantisZip.UI.Avalonia.Tests;

/// <summary>
/// 完整档「总大小」卡的显隐回归：压缩进行中（只有 TotalBytes、压缩后字节还没回填）时必须出现，
/// 否则单包压缩全程只有 5 张卡（2026-12-04 用户真机截图）。
/// </summary>
public class ProgressTotalSizeCardTests
{
    private static ArchiveProgress MidwayReport() => new()
    {
        PercentComplete = 2,
        TotalFiles = 483,
        ProcessedFiles = 30,
        TotalBytes = 781L * 1024 * 1024,
        ProcessedBytes = 15L * 1024 * 1024,
        CompressedFiles = 465,
        StoreOnlyFiles = 18,
    };

    [AvaloniaFact]
    public void CompressMidway_ShowsTotalSizeCard_AndNotifiesVisibility()
    {
        var vm = new ProgressViewModel { IsCompressFlow = true, DetailLevel = ProgressDetailLevel.Full };
        var seen = new List<string>();
        ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != null)
                seen.Add(e.PropertyName);
        };

        vm.SetProgress(MidwayReport());

        Assert.False(vm.HasStatsCompression);
        Assert.NotEmpty(vm.StatsTotalSizeValue);
        Assert.True(vm.ShowStatsTotalSizeCard);
        // 派生属性的显隐必须挂在源属性上，不能只挂在「压缩后回填」那条分支
        Assert.Contains(nameof(ProgressViewModel.ShowStatsTotalSizeCard), seen);
    }

    [AvaloniaFact]
    public void CompressBackfill_HandsCardOverToVolumeCard()
    {
        var vm = new ProgressViewModel { IsCompressFlow = true, DetailLevel = ProgressDetailLevel.Full };
        vm.SetProgress(MidwayReport());
        Assert.True(vm.ShowStatsTotalSizeCard);

        // 收尾后置回填压缩后字节 → 「体积」卡接管，「总大小」让位（同屏会重复）
        vm.SetProgress(new ArchiveProgress
        {
            PercentComplete = 100,
            TotalBytes = 781L * 1024 * 1024,
            TotalCompressedBytes = 780L * 1024 * 1024,
        });

        Assert.True(vm.HasStatsCompression);
        Assert.False(vm.ShowStatsTotalSizeCard);
    }
}
