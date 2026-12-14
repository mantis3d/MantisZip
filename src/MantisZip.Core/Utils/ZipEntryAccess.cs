using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace MantisZip.Core.Utils;

/// <summary>
/// 中央目录里与解密相关的一条记录（仅供 WinZip AES 自研路径使用）。
/// </summary>
internal readonly record struct ZipAesEntryInfo(
    string EntryName,
    ushort Flags,
    ushort CompressionMethod,
    uint Crc32,
    long CompressedSize,
    long UncompressedSize,
    uint LocalHeaderOffset,
    byte[] RawExtraField);

/// <summary>
/// ZIP 条目读取的统一入口 —— issue #91 的接入点。
///
/// <para>
/// 非 AES 条目完全沿用 SharpCompress 的 <c>OpenEntryStream()</c>（行为零变化）。
/// AES 条目改走自研 <see cref="ZipWinZipAes"/> 解密层：因为 SharpCompress 把密码
/// 写死成 UTF-8 派生，没有任何公开入口能换密码字节，GBK 密码写出的包永远失败。
/// </para>
///
/// <para>
/// 密码字节编码采用<strong>自动探测</strong>：依次试 UTF-8 → 系统 ANSI 代码页 → GBK → GB18030，
/// 由 PBKDF2 派生出的 2 字节 verifier 判定命中（256 分之一的误判率由随后的 HMAC-SHA1
/// 认证码兜底，实际等于零）。命中后解码、解压、校验全部沿用该编码，所以密码校验 /
/// 测试 / 预览 / 解压四个入口天然同一套策略。用户无需改 Windows 区域设置。
/// </para>
/// </summary>
internal static class ZipEntryAccess
{
    /// <summary>同时缓存的最多压缩包数量（AES 包极少，缓存只为避免并行解压时重复解析中央目录）。</summary>
    private const int MaxCachedArchives = 8;

    private static readonly object CacheLock = new();
    private static readonly Dictionary<string, (long Length, DateTime WriteTime, List<ZipAesEntryInfo> Entries)> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 打开条目的<strong>明文</strong>读取流（已解密且已解压）。AES 条目在读到末尾时会校验
    /// HMAC 认证码（及 AE-1 的 CRC32），失败抛 <see cref="InvalidFormatException"/>。
    /// </summary>
    /// <param name="archivePath">压缩包路径（AES 路径需要它自行定位本地头）。</param>
    /// <param name="entry">SharpCompress 枚举出的条目（用其 Key 匹配中央目录记录）。</param>
    /// <param name="password">用户输入的密码（string，本层负责编码探测）。</param>
    internal static Stream OpenReadStream(string archivePath, IArchiveEntry entry, string? password)
    {
        if (!entry.IsEncrypted)
            return entry.OpenEntryStream();

        // WinZip AES 条目：有密码走自研解密层（它自己校验 HMAC/CRC）；
        // 没密码则交回 SharpCompress，由下面的 CRC 兜底层拦住静默垃圾数据。
        var info = string.IsNullOrEmpty(password) ? null : FindAesEntry(archivePath, entry.Key);
        if (info is not null)
            return OpenAesReadStream(archivePath, info.Value, password!);

        return OpenZipCryptoStream(entry, verifyCrc: true);
    }

    /// <summary>
    /// 传统 ZipCrypto（以及「AES 但缺密码」）条目的读取流，外面套一层密码错误归一化。
    ///
    /// <para>
    /// <b>为什么需要这一层</b>：SharpCompress 校验 ZipCrypto 密码时只比对 12 字节加密头里的
    /// <b>1 个校验字节</b>，错密码有 1/256 概率「碰巧通过」，随后把解出来的垃圾当成功返回——
    /// 实测 400 次缺密码里有 3 次不抛任何异常、直接给出 88 字节乱码；另有约 1/400 概率在
    /// inflate 阶段抛 <see cref="ZlibException"/> 而不是 <c>CryptographicException</c>。
    /// 于是同一个用例既可能拿不到异常、也可能拿到两种异常之一（既有 flaky 的根因）。
    /// </para>
    /// <para>
    /// 本层做两件事：① 把 inflate 阶段的 <see cref="ZlibException"/> 与
    /// <c>CryptographicException</c> 统一成「密码错误」；② 读到末尾按中央目录的 CRC32 复核
    /// 明文，不符同样判密码错误。这样「密码错/缺密码」永远是同一种异常。
    /// </para>
    /// </summary>
    private static Stream OpenZipCryptoStream(IArchiveEntry entry, bool verifyCrc)
    {
        Stream inner;
        try
        {
            inner = entry.OpenEntryStream();
        }
        catch (Exception ex) when (IsPasswordFailure(ex))
        {
            throw PasswordFailure(entry.Key, ex);
        }

        // Crc/Size 为负表示 SharpCompress 没拿到（数据描述符或畸形包）→ 无法复核，只做异常归一
        long crc = entry.Crc;
        long size = entry.Size;
        bool canVerify = verifyCrc && crc >= 0 && crc <= uint.MaxValue && size >= 0;
        return new CryptoVerifiedStream(inner, entry.Key, canVerify ? (uint)crc : null);
    }

    /// <summary>属于「密码不对」的异常集合（SharpCompress 对不同压缩方法会抛不同类型）。</summary>
    private static bool IsPasswordFailure(Exception ex)
        => ex is SharpCompress.Common.CryptographicException
           or SharpCompress.Compressors.Deflate.ZlibException;

    /// <summary>统一的密码错误异常：消息含 "password"，供 <c>PasswordService</c> 的启发式归类识别。</summary>
    private static InvalidFormatException PasswordFailure(string? entryName, Exception? inner = null)
    {
        var detail = inner is null ? string.Empty : $" ({inner.GetType().Name})";
        return new InvalidFormatException(
            $"bad password: entry '{entryName}' could not be decrypted (wrong or missing password){detail}");
    }

    /// <summary>
    /// 把条目的明文内容完整读出并写入 <paramref name="destination"/>（带进度回调）。
    /// 等价于 SharpCompress 的 <c>WriteTo</c>，但 AES 条目走自研层。
    /// </summary>
    /// <param name="onProgress">每写完一块回调一次（已写字节数）。</param>
    internal static void WriteTo(
        string archivePath,
        IArchiveEntry entry,
        Stream destination,
        string? password,
        Action<long>? onProgress = null,
        int bufferSize = 65536)
    {
        if (!entry.IsEncrypted)
        {
            entry.WriteTo(destination, CreateCrcOptions(), MakeProgress(onProgress));
            return;
        }

        var info = string.IsNullOrEmpty(password) ? null : FindAesEntry(archivePath, entry.Key);
        if (info is not null)
        {
            using var aes = OpenAesReadStream(archivePath, info.Value, password!);
            CopyStream(aes, destination, bufferSize, onProgress);
            return;
        }

        // 传统 ZipCrypto / AES 缺密码：与 OpenReadStream 共用同一套密码错误归一化，
        // 并把 SharpCompress 自己的 WriteTo 换成显式拷贝 —— 它在错密码时同样会
        // 静默输出垃圾（校验字节 1/256 假阳性），且把 ZlibException 原样漏出去。
        using var plain = OpenZipCryptoStream(entry, verifyCrc: true);
        CopyStream(plain, destination, bufferSize, onProgress);
    }

    /// <summary>把 <paramref name="source"/> 完整拷进 <paramref name="destination"/>，逐块回调累计字节数。</summary>
    private static void CopyStream(Stream source, Stream destination, int bufferSize, Action<long>? onProgress)
    {
        var buffer = new byte[bufferSize];
        long written = 0;
        while (true)
        {
            int read = source.Read(buffer, 0, buffer.Length);
            if (read <= 0) break;
            destination.Write(buffer, 0, read);
            written += read;
            onProgress?.Invoke(written);
        }
    }

    /// <summary>
    /// 套在「加密条目明文流」外面的兜底层：把 SharpCompress 在密码不匹配时的多种表现
    /// （抛 <c>CryptographicException</c> / 抛 <see cref="ZlibException"/> / 什么都不抛却返回垃圾）
    /// 统一收敛成一个「密码错误」异常。
    ///
    /// <para>
    /// 收尾判定发生在两个地方：读到 EOF、以及 <see cref="Dispose"/>（调用方可能读够就不再读）。
    /// 两处都只触发一次，避免重复抛。
    /// </para>
    /// </summary>
    private sealed class CryptoVerifiedStream : Stream
    {
        private readonly Stream _inner;
        private readonly string? _entryName;
        private readonly uint? _expectedCrc;
        private readonly bool _verifyCrc;
        private uint _crc = 0xFFFFFFFFu;
        private long _total;
        private bool _completed;
        private bool _disposed;

        internal CryptoVerifiedStream(Stream inner, string? entryName, uint? expectedCrc)
        {
            _inner = inner;
            _entryName = entryName;
            _expectedCrc = expectedCrc;
            _verifyCrc = expectedCrc.HasValue;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            int read;
            try
            {
                read = _inner.Read(buffer, offset, count);
            }
            catch (Exception ex) when (IsPasswordFailure(ex))
            {
                // 错密码在 inflate 阶段的表现之一：直接归一，别让它冒成「格式损坏」
                _completed = true;
                throw PasswordFailure(_entryName, ex);
            }

            if (read > 0)
            {
                _total += read;
                if (_verifyCrc)
                    _crc = ZipWinZipAes.Crc32(_crc, buffer.AsSpan(offset, read));
            }
            else
            {
                EnsureIntegrity();
            }
            return read;
        }

        /// <summary>读到 EOF（或提前停止）时复核 CRC；不符即判密码错误。</summary>
        private void EnsureIntegrity()
        {
            if (_completed) return;
            _completed = true;
            if (!_verifyCrc || _expectedCrc is not uint expected) return;

            uint actual = _crc ^ 0xFFFFFFFFu;
            if (actual != expected)
            {
                throw PasswordFailure(
                    _entryName,
                    new SharpCompress.Common.CryptographicException(
                        $"CRC mismatch: expected 0x{expected:X8}, actual 0x{actual:X8} after {_total} bytes"));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;
                // ⚠️ 这里**故意不做** CRC 复核：
                //  ① 预读头部（ExtractHeadAsync 只取前 4KB）和「超上限提前停止」都不读到 EOF，
                //     此时 CRC 必然不符 —— 在此抛异常会把「文件太大」「正常预览」误判成密码错误，
                //     还会在异常栈展开期间用新异常盖掉真正的 EntryTooLargeException。
                //  ② 复核只在 Read 读到 EOF 时做（Read 内调用 EnsureIntegrity）。
                if (disposing)
                    _inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>是否为 WinZip AES 条目（供密码校验层短路用）。</summary>
    internal static bool IsWinZipAesEntry(string archivePath, string entryName)
        => FindAesEntry(archivePath, entryName) is not null;

    /// <summary>
    /// 归档内任意一个 WinZip AES 条目的名字（没有 AES 条目时返回 null）。
    /// 密码校验层用它挑「待验证条目」：AES 包不依赖 SharpCompress 的 IsEncrypted 语义。
    /// </summary>
    internal static string? FindAnyAesEntryName(string archivePath)
    {
        var entries = GetAesEntries(archivePath);
        return entries.Count == 0 ? null : entries[0].EntryName;
    }

    /// <summary>
    /// AES 密码校验的三态结果。密码校验层要据此区分「密码不对」与「包坏了」——
    /// 两者都表现为「这个密码打不开」，但给用户的文案与后续动作完全不同。
    /// </summary>
    internal enum AesPasswordCheck
    {
        /// <summary>该密码（任一候选编码）匹配 2 字节 verifier。</summary>
        Match,

        /// <summary>verifier 读到了但全部候选都不匹配 —— 确定是密码不对。</summary>
        Mismatch,

        /// <summary>读不到 verifier（本地头缺失 / 0x9901 非法 / 密文长度算不出）—— 包结构坏了。</summary>
        ArchiveDamaged,
    }

    /// <summary>
    /// 直接用密码校验 AES 条目的 2 字节 verifier —— 不读正文、不解压，最快路径。
    /// 返回 true = 该密码（任一候选编码）匹配；false = 不匹配**或**包已损坏（无法区分，用
    /// <see cref="CheckAesPassword"/> 取三态）。
    /// </summary>
    internal static bool VerifyAesPassword(string archivePath, string entryName, string password)
        => CheckAesPassword(archivePath, entryName, password) == AesPasswordCheck.Match;

    /// <summary>
    /// 三态版密码校验：区分「密码不对」与「包结构损坏」。
    /// <para>
    /// 为什么必须区分：AES 条目的 verifier 是确定性的 —— 读到了就一定判得准，
    /// 读不到说明包本身坏了。旧实现把「读不到」也归成 false（= 密码错），
    /// 于是损坏包被报成「密码错误」，用户反复重输密码永远打不开。
    /// </para>
    /// </summary>
    internal static AesPasswordCheck CheckAesPassword(string archivePath, string entryName, string password)
    {
        var info = FindAesEntry(archivePath, entryName);
        if (info is null)
            return AesPasswordCheck.Mismatch;   // 该名字不是 AES 条目：无从校验，按不匹配交回调用方

        try
        {
            // 数据区起点必须按「这个条目自己的」LocalHeaderOffset 算（issue #98）：
            // ZIP 允许在首个加密条目之前放未加密的目录条目，写死 offset 0 时
            // 会把目录条目的数据区（或下一个 LFH 的字节）当成 salt + verifier，
            // 于是正确密码恒被判错。OpenAesReadStream 早就用的是条目偏移，此处与之对齐。
            using var fs = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            long dataStart = ReadDataStart(fs, info.Value.LocalHeaderOffset);
            var layout = ReadAesDataLayout(fs, dataStart, info.Value);
            if (layout is null)
                return AesPasswordCheck.ArchiveDamaged;

            var matches = DiscoverPasswordBytes(layout.Value.Salt, layout.Value.StoredVerifier, layout.Value.KeyLength, password);
            return matches.Count > 0 ? AesPasswordCheck.Match : AesPasswordCheck.Mismatch;
        }
        catch (InvalidFormatException)
        {
            // 本地头签名缺失等结构性问题 —— 不是密码的锅
            return AesPasswordCheck.ArchiveDamaged;
        }
    }

    // ── 内部实现 ───────────────────────────────────────────────

    private static ExtractionOptions CreateCrcOptions() => new() { CheckCrc = true, BufferSize = 65536 };

    private static IProgress<ProgressReport>? MakeProgress(Action<long>? onProgress)
        => onProgress is null ? null : new InlineProgress<ProgressReport>(rep => onProgress(rep.BytesTransferred));

    /// <summary>
    /// 在中央目录里查找该条目对应的 AES 记录（按条目名精确匹配）。
    /// 返回 null 表示：不是 AES 条目、或中央目录解析不了（ZIP64 / 非标准布局）→ 调用方回落到 SharpCompress。
    /// </summary>
    private static ZipAesEntryInfo? FindAesEntry(string archivePath, string? entryName)
    {
        if (string.IsNullOrEmpty(entryName))
            return null;

        var entries = GetAesEntries(archivePath);
        if (entries.Count == 0)
            return null;

        var normalized = ArchivePath.Normalize(entryName);
        foreach (var e in entries)
        {
            if (string.Equals(e.EntryName, entryName, StringComparison.Ordinal))
                return e;
        }
        foreach (var e in entries)
        {
            if (string.Equals(ArchivePath.Normalize(e.EntryName), normalized, StringComparison.Ordinal))
                return e;
        }
        return null;
    }

    private static List<ZipAesEntryInfo> GetAesEntries(string archivePath)
    {
        var fileInfo = new FileInfo(archivePath);
        if (!fileInfo.Exists)
            return [];

        lock (CacheLock)
        {
            if (Cache.TryGetValue(archivePath, out var cached)
                && cached.Length == fileInfo.Length
                && cached.WriteTime == fileInfo.LastWriteTimeUtc)
            {
                return cached.Entries;
            }
        }

        List<ZipAesEntryInfo> list;
        try
        {
            using var fs = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var (cdOffset, entryCount, _) = ZipBinaryRewriter.ReadEocd(fs);
            var cds = ZipBinaryRewriter.ReadCentralDirectory(fs, cdOffset, entryCount);

            list = [];
            foreach (var cd in cds)
            {
                if ((cd.Flags & 0x0001) == 0)
                    continue;   // 未加密
                if (!ZipWinZipAes.TryReadExtraInfo(cd.RawExtraField, out _))
                    continue;   // 传统 ZipCrypto（没有 0x9901）
                list.Add(new ZipAesEntryInfo(
                    cd.FileName,
                    cd.Flags,
                    cd.CompressionMethod,
                    cd.Crc32,
                    cd.CompressedSize,
                    cd.UncompressedSize,
                    cd.LocalHeaderOffset,
                    cd.RawExtraField));
            }
        }
        catch (Exception ex) when (ex is ZipCopyModeException or InvalidDataException or IOException or ArgumentException)
        {
            // 中央目录不可解析（ZIP64 / 加密的中央目录 / 畸形包）→ 本次按「无 AES 条目」处理，
            // 交给 SharpCompress 走既有 UTF-8 路径（行为与改动前一致，不会更差）。
            CoreLog.Info($"ZipEntryAccess: 中央目录不可解析，跳过 AES 自研路径: {ex.Message}");
            list = [];
        }

        lock (CacheLock)
        {
            if (Cache.Count >= MaxCachedArchives)
                Cache.Clear();
            Cache[archivePath] = (fileInfo.Length, fileInfo.LastWriteTimeUtc, list);
        }
        return list;
    }

    /// <summary>
    /// 读取本地文件头得到数据区起点：LFH(30) + nameLen + extraLen。
    /// <paramref name="localHeaderOffset"/> 为该条目在包内的本地头偏移。
    /// <para>
    /// 调用方必须传**当前条目自己的**偏移，不能用 0 代替 —— 第一个条目可能是未加密的目录条目
    /// （7-Zip 收目录时就会写 `folder/`），此时 offset 0 指向的根本不是加密条目（issue #98）。
    /// </para>
    /// </summary>
    private static long ReadDataStart(Stream stream, uint localHeaderOffset)
    {
        stream.Seek(localHeaderOffset, SeekOrigin.Begin);
        Span<byte> head = stackalloc byte[30];
        int read = stream.Read(head);
        if (read < 30 || BinaryPrimitives.ReadUInt32LittleEndian(head) != 0x04034b50)
            throw new InvalidFormatException("WinZip AES: local file header not found");

        ushort nameLength = BinaryPrimitives.ReadUInt16LittleEndian(head[26..]);
        ushort extraLength = BinaryPrimitives.ReadUInt16LittleEndian(head[28..]);
        return localHeaderOffset + 30L + nameLength + extraLength;
    }

    private readonly record struct AesDataLayout(byte[] Salt, ushort StoredVerifier, int KeyLength, long CipherLength);

    /// <summary>
    /// 从数据区起点读出 salt / verifier，并算出密文长度
    /// （compSize = saltLen + 2 + 密文 + 10 字节认证码）。
    /// </summary>
    private static AesDataLayout? ReadAesDataLayout(Stream stream, long dataStart, ZipAesEntryInfo info)
    {
        if (!ZipWinZipAes.TryReadExtraInfo(info.RawExtraField, out var extra))
            return null;

        int saltLength = ZipWinZipAes.SaltLength(extra.Strength);
        int keyLength = ZipWinZipAes.KeyLength(extra.Strength);
        if (saltLength == 0 || keyLength == 0)
            return null;

        long cipherLength = info.CompressedSize - saltLength - 2 - ZipWinZipAes.AuthenticationCodeLength;
        if (cipherLength < 0)
            return null;

        stream.Seek(dataStart, SeekOrigin.Begin);
        var salt = new byte[saltLength];
        int read = 0;
        while (read < saltLength)
        {
            int n = stream.Read(salt, read, saltLength - read);
            if (n <= 0)
                return null;
            read += n;
        }

        var verifierBytes = new byte[2];
        read = 0;
        while (read < 2)
        {
            int n = stream.Read(verifierBytes, read, 2 - read);
            if (n <= 0)
                return null;
            read += n;
        }

        ushort storedVerifier = BinaryPrimitives.ReadUInt16LittleEndian(verifierBytes);
        return new AesDataLayout(salt, storedVerifier, keyLength, cipherLength);
    }

    /// <summary>
    /// 自动探测密码字节编码：逐个候选派生密钥、比对 2 字节 verifier，返回所有命中的候选。
    /// 空列表 = 密码错误（该条目的密码不由任何已知编码表示）。
    /// </summary>
    private static List<ZipWinZipAes.PasswordBytes> DiscoverPasswordBytes(
        byte[] salt, ushort storedVerifier, int keyLength, string password)
    {
        var matches = new List<ZipWinZipAes.PasswordBytes>(1);
        foreach (var candidate in ZipWinZipAes.CandidatePasswordBytes(password))
        {
            var derived = ZipWinZipAes.DeriveKey(candidate.Bytes, salt, keyLength);
            ushort actual = BinaryPrimitives.ReadUInt16LittleEndian(derived.AsSpan(2 * keyLength, 2));
            if (actual == storedVerifier)
                matches.Add(candidate);
        }
        return matches;
    }

    /// <summary>
    /// 打开 AES 条目：定位 → 探测密码编码 → 解密 → 解压 → （可选）CRC 校验。
    /// verifier 不匹配时抛 <see cref="InvalidFormatException"/>（消息含 "bad password"，
    /// 既有 <c>PasswordService</c> / <c>ArchiveService</c> 的密码启发式直接命中）。
    /// </summary>
    private static Stream OpenAesReadStream(string archivePath, ZipAesEntryInfo info, string password)
    {
        var fs = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        Stream? current = null;
        try
        {
            long dataStart = ReadDataStart(fs, info.LocalHeaderOffset);
            var layout = ReadAesDataLayout(fs, dataStart, info)
                ?? throw new InvalidFormatException($"WinZip AES: 条目的 0x9901 扩展字段非法: {info.EntryName}");

            // 中央目录里的 method 字段对 AES 条目恒为 99（AES 标记），真正的压缩方法在 0x9901 的
            // ActualMethod 里 —— 拿 method 99 去分派必然落到「不支持」，issue #91 语料即 Deflate(8)。
            if (!ZipWinZipAes.TryReadExtraInfo(info.RawExtraField, out var extraInfo))
                throw new InvalidFormatException($"WinZip AES: 条目的 0x9901 扩展字段非法: {info.EntryName}");

            var candidates = DiscoverPasswordBytes(layout.Salt, layout.StoredVerifier, layout.KeyLength, password);
            if (candidates.Count == 0)
                throw ZipWinZipAes.WrongPassword();

            // 用第一个命中的编码（顺序 = UTF-8 → 系统 ANSI → GBK → GB18030，与旧行为的 UTF-8 优先一致）
            var derived = Derive(salt: layout.Salt, passwordBytes: candidates[0].Bytes, keyLength: layout.KeyLength);

            long cipherStart = dataStart + layout.Salt.Length + 2;

            // 认证码位于条目数据末尾 10 字节
            var expectedMac = new byte[ZipWinZipAes.AuthenticationCodeLength];
            fs.Seek(cipherStart + layout.CipherLength, SeekOrigin.Begin);
            int macRead = 0;
            while (macRead < expectedMac.Length)
            {
                int n = fs.Read(expectedMac, macRead, expectedMac.Length - macRead);
                if (n <= 0)
                    throw new InvalidFormatException($"WinZip AES: 认证码缺失: {info.EntryName}");
                macRead += n;
            }

            var cipherRegion = new SubStream(fs, cipherStart, layout.CipherLength, leaveOpen: true);
            var decrypt = new WinZipAesDecryptStream(
                cipherRegion,
                layout.CipherLength,
                derived.EncryptionKey,
                derived.MacKey,
                expectedMac);

            // AES 包裹的只是压缩后字节，内层压缩方法与普通条目一致（0x9901 的 ActualMethod）。
            // 注意：SharpCompress 自己的 AES 分支只覆盖 None/Deflate 的少数方法，且把 LZMA 一律判成
            // 「LZMA with pkware encryption」—— 那是 ZipCrypto 的限制，WinZip AES 下并不成立
            // （实测 AES + LZMA 包可正常解出）。这里按实际方法分派，保住 #91 之前
            // （v0.5.7 纯 SharpCompress 路径）能读的全部方法。
            Stream decompressed = extraInfo.ActualMethod switch
            {
                0 => decrypt, // Store
                8 => new System.IO.Compression.DeflateStream(decrypt, CompressionMode.Decompress, leaveOpen: false),
                9 => new SharpCompress.Compressors.Deflate64.Deflate64Stream(
                    decrypt, SharpCompress.Compressors.CompressionMode.Decompress),
                12 => SharpCompress.Compressors.BZip2.BZip2Stream.Create(
                    decrypt,
                    SharpCompress.Compressors.CompressionMode.Decompress,
                    decompressConcatenated: false,
                    leaveOpen: false,
                    tolerateTruncatedStream: false),
                14 => OpenLzmaStream(decrypt),
                98 => OpenPpmdStream(decrypt),
                _ => throw new NotSupportedException(
                    $"WinZip AES: 该条目的压缩方法不受支持（方法 {extraInfo.ActualMethod}，条目 {info.EntryName}）。"
                    + " WinZip AES: unsupported inner compression method for this entry. "
                    + "本程序支持 Store / Deflate / Deflate64 / BZip2 / LZMA / PPMd，其余方法请用支持该格式的工具解压。"),
            };

            // AE-1（version 1）在头里带真实 CRC32；AE-2（version 2）CRC 字段恒为 0，完整性由 HMAC 负责
            if (extraInfo.Version == 1 && info.Crc32 != 0)
                decompressed = new Crc32VerifyingStream(decompressed, info.Crc32, info.EntryName);

            current = decompressed;
            return current;
        }
        catch
        {
            current?.Dispose();
            fs.Dispose();
            throw;
        }
    }

    /// <summary>
    /// ZIP 里的 PPMd 条目在压缩数据最前面带 2 字节属性（模型阶数 + 分配器大小），
    /// 需要先读出来构造 <c>PpmdProperties</c>，剩余字节才是 PPMd 码流。
    /// 与 SharpCompress 自己的 ZIP PPMd 分支（<c>ZipFilePart.CreateDecompressionStream</c>）一致。
    /// </summary>
    private static Stream OpenPpmdStream(Stream source)
    {
        Span<byte> properties = stackalloc byte[2];
        source.ReadExactly(properties);
        var ppmProperties = new SharpCompress.Compressors.PPMd.PpmdProperties(properties);
        return SharpCompress.Compressors.PPMd.PpmdStream.Create(ppmProperties, source, compress: false);
    }

    /// <summary>
    /// ZIP 里的 LZMA 条目数据以「版本号(2) + 属性长度(2) + 属性 + 码流」开头，
    /// 属性长度实测恒为 5。码流自带结束标记（EOS），所以用两参 <c>Create(properties, stream)</c>
    /// 即可解到底 —— 传 inSize/outSize 反而在部分样本上抛 <c>DataErrorException: Data Error</c>。
    /// </summary>
    private static Stream OpenLzmaStream(Stream source)
    {
        Span<byte> header = stackalloc byte[4];
        source.ReadExactly(header);
        int propertiesLength = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
        if (propertiesLength is <= 0 or > 8)
            throw new InvalidFormatException($"WinZip AES: LZMA 属性长度非法（{propertiesLength}）");

        var properties = new byte[propertiesLength];
        source.ReadExactly(properties);
        return SharpCompress.Compressors.LZMA.LzmaStream.Create(properties, source, leaveOpen: false);
    }

    /// <summary>由密码字节派生三元组（加密密钥 / 认证密钥）。</summary>
    private static DerivedKey Derive(byte[] salt, byte[] passwordBytes, int keyLength)
    {
        var keyMaterial = ZipWinZipAes.DeriveKey(passwordBytes, salt, keyLength);
        var encryptionKey = keyMaterial.AsSpan(0, keyLength).ToArray();
        var macKey = keyMaterial.AsSpan(keyLength, keyLength).ToArray();
        return new DerivedKey(encryptionKey, macKey);
    }

    private readonly record struct DerivedKey(byte[] EncryptionKey, byte[] MacKey);

    /// <summary>只读、限制在某段字节区间上的文件视图（不复制数据、不缓冲）。</summary>
    private sealed class SubStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _start;
        private readonly long _totalLength;
        private readonly bool _leaveOpen;
        private long _remaining;

        internal SubStream(Stream inner, long start, long totalLength, bool leaveOpen)
        {
            _inner = inner;
            _start = start;
            _totalLength = totalLength;
            _leaveOpen = leaveOpen;
            _remaining = totalLength;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _totalLength;
        public override long Position
        {
            get => _totalLength - _remaining;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining <= 0) return 0;
            if (count > _remaining) count = (int)_remaining;

            _inner.Seek(_start + (_totalLength - _remaining), SeekOrigin.Begin);
            int read = _inner.Read(buffer, offset, count);
            if (read > 0) _remaining -= read;
            return read;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_leaveOpen)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
