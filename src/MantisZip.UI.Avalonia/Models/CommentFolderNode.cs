using MantisZip.Core.Services;
using MantisZip.UI.Avalonia.Services;

namespace MantisZip.UI.Avalonia.Models;

/// <summary>
/// 目录树顶部的「注释」并列节点（issue #85）：位于根目录节点上方、与根节点平级，
/// 无子节点；选中时预览包级注释或 7z SFX 配置文本，不改变当前目录 <c>CurrentFolder</c>。
/// </summary>
public sealed class CommentFolderNode : FolderNode
{
    /// <summary>哨兵路径：不会与任何真实包内目录路径冲突。</summary>
    public const string SentinelFullPath = "\0comment";

    public CommentFolderNode(string? displayName = null)
    {
        Name = displayName ?? LocalizationManager.T("Tree_ArchiveCommentNode");
        FullPath = SentinelFullPath;
    }

    public override string? IconKey => "IconChat";
}
