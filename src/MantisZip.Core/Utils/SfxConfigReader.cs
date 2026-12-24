using System.Text;

namespace MantisZip.Core.Utils;

/// <summary>
/// 7z SFX（及同类覆盖层配置自解压包）配置段读取（issue #85）。
/// <para>
/// 7z SFX 模块在 PE 镜像覆盖层里写入 <c>;!@Install@!UTF-8!</c> … <c>!@InstallEnd@!</c> 定界的 UTF-8 配置文本，
/// 7z.dll 只把压缩载荷当归档读，不会暴露这段配置，因此直接按定界串在覆盖层有界扫描提取。
/// </para>
/// </summary>
public static class SfxConfigReader
{
    private const string ConfigStartMarker = ";!@Install@!UTF-8!";
    private const string ConfigEndMarker = "!@InstallEnd@!";
    private const int ScanChunkBytes = 64 * 1024;

    // 定界串前的分隔行（7z 常见为 \r\n），正文从 ConfigStartMarker 下一行开始截取还是保留头尾定界串？
    // 与 issue #85 一致：展示完整配置段文本（含 ;!@Install@!UTF-8! 头尾标记），方便用户对照 SFX 原配置。

    /// <summary>
    /// 尝试在自解压 exe 的 PE 覆盖层中读取 SFX 配置文本；找不到、非 PE 或读取失败返回 null。
    /// </summary>
    public static string? TryReadConfig(string filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !SfxProbe.TryGetOverlayStart(filePath, out long overlayStart))
                return null;

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            long length = fs.Length;
            byte[] startMarker = Encoding.ASCII.GetBytes(ConfigStartMarker);
            byte[] endMarker = Encoding.ASCII.GetBytes(ConfigEndMarker);

            // 1) 覆盖层前向窗口：镜像末尾之后最多 ForwardScanBytes（真实 7z SFX 配置就紧跟镜像末尾）
            long windowEnd = Math.Min(length, overlayStart + SfxProbe.ForwardScanBytes);
            long startPos = IndexOfMarker(fs, overlayStart, windowEnd, startMarker);

            // 2) 兜底尾窗：个别重打包 SFX 把配置放在文件末尾附近（须仍在覆盖层内）
            if (startPos < 0)
            {
                long tailStart = Math.Max(overlayStart, length - SfxProbe.TailWindowBytes);
                if (tailStart < length)
                    startPos = IndexOfMarker(fs, tailStart, length, startMarker);
            }

            if (startPos < 0)
                return null;

            // 结束定界串最多向后找 ForwardScanBytes（配置段通常只有几百字节，上限防呆截断损坏文件）
            long searchEnd = Math.Min(length, startPos + SfxProbe.ForwardScanBytes);
            long endPos = IndexOfMarker(fs, startPos + startMarker.Length, searchEnd, endMarker);
            if (endPos < 0)
                return null;

            int byteCount = (int)(endPos + endMarker.Length - startPos);
            var buffer = new byte[byteCount];
            fs.Seek(startPos, SeekOrigin.Begin);
            if (ReadFully(fs, buffer, 0, byteCount) != byteCount)
                return null;

            var text = Encoding.UTF8.GetString(buffer).TrimStart('\uFEFF').Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (Exception ex)
        {
            CoreLog.Trace("SfxConfigReader.TryReadConfig: failed for {0}: {1}", filePath, ex.Message);
            return null;
        }
    }

    /// <summary>在 [<paramref name="start"/>, <paramref name="end"/>) 内分块查找标记字节序列，块间保留重叠防切断。</summary>
    private static long IndexOfMarker(FileStream fs, long start, long end, byte[] marker)
    {
        if (end - start < marker.Length)
            return -1;

        fs.Seek(start, SeekOrigin.Begin);
        var buffer = new byte[ScanChunkBytes + marker.Length - 1];
        int carry = 0;
        long pos = start;

        while (pos < end)
        {
            int want = (int)Math.Min(ScanChunkBytes, end - pos);
            int read = ReadFully(fs, buffer, carry, want);
            if (read <= 0)
                break;

            int total = carry + read;
            int idx = buffer.AsSpan(0, total).IndexOf(marker);
            if (idx >= 0)
                return pos - carry + idx;

            carry = Math.Min(marker.Length - 1, total);
            Buffer.BlockCopy(buffer, total - carry, buffer, 0, carry);
            pos += read;
        }

        return -1;
    }

    private static int ReadFully(FileStream fs, byte[] buffer, int offset, int count)
    {
        int total = 0;
        while (total < count)
        {
            int read = fs.Read(buffer, offset + total, count - total);
            if (read <= 0)
                break;
            total += read;
        }
        return total;
    }
}
