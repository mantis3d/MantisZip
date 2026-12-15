using Xunit;

namespace MantisZip.Tests.Utils;

/// <summary>
/// 禁用并行的测试集合：<see cref="TempPathsTests"/> 会改进程级静态
/// <c>TempPaths.DirOverride</c>，虽然每个用例都用 <c>using</c> 还原，但**窗口期内**别的集合若正好读
/// <c>TempPaths.Dir</c>（<c>%TEMP%\MantisZip\HeadExtract</c> 快照、字体预览落盘断言）就会看到被改走的根。
/// 这类失败只在并行调度恰好交错时出现，复现成本极高，直接关掉并行更划算
/// （与 <c>ArchiveHeadMemory</c> / <c>RegistryTests</c> 同一处置方式）。
/// </summary>
[CollectionDefinition("TempPaths", DisableParallelization = true)]
public class TempPathsCollection { }
