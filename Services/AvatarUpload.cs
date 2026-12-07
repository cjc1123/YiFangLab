using System.Buffers.Binary;
using System.IO.Compression;

namespace YiFangLab.Services;

/// <summary>
/// Validates uploaded avatars by size, file signature and structure. The browser-declared
/// content type and file extension are not trusted.
/// 魔数对得上只说明「看起来像」某种图片：截断的 PNG、只有文件头的 JPEG 同样能过魔数检查，
/// 入库后会在所有带头像的地方渲染成破图，而且用户自己没法清掉。所以入库前还要把结构、
/// 校验和与像素数据真正走一遍。
/// </summary>
public static class AvatarUpload
{
    public const long MaxBytes = 1024 * 1024;

    /// <summary>像素数据解压上限：1 MB 的图片不该解出几十 MB，挡住压缩炸弹。</summary>
    private const int MaxDecodedBytes = 32 * 1024 * 1024;

    /// <summary>宽高上限：头像不需要超大尺寸，超出即视为不可用。</summary>
    private const int MaxDimension = 8192;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly uint[] CrcTable = BuildCrcTable();

    public static async Task<(byte[] Data, string ContentType)?> TryReadAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > MaxBytes)
        {
            return null;
        }

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(buffer, cancellationToken);

        var data = buffer.ToArray();
        var contentType = DetectContentType(data);
        if (contentType is null || !IsDecodable(data, contentType))
        {
            return null;
        }

        return (data, contentType);
    }

    public static string? DetectContentType(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (data.Length >= 8 && data[..8].SequenceEqual(PngSignature))
        {
            return "image/png";
        }

        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }

    /// <summary>按内容类型做结构校验：PNG 要能真正解出像素，JPEG 要有帧头与扫描数据，WebP 要有图像块。</summary>
    public static bool IsDecodable(ReadOnlySpan<byte> data, string contentType) => contentType switch
    {
        "image/png" => IsPngDecodable(data),
        "image/jpeg" => IsJpegDecodable(data),
        "image/webp" => IsWebpDecodable(data),
        _ => false
    };

    private static bool IsPngDecodable(ReadOnlySpan<byte> data)
    {
        if (data.Length < 8 + 25 || !data[..8].SequenceEqual(PngSignature))
        {
            return false;
        }

        var offset = 8;
        var width = 0;
        var height = 0;
        var bitDepth = 0;
        var colorType = 0;
        var interlace = 0;
        var sawHeader = false;
        var sawEnd = false;
        using var idat = new MemoryStream();

        while (offset + 8 <= data.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));
            if (length > int.MaxValue - 12)
            {
                return false;
            }

            var chunkLength = (int)length;
            var payloadStart = offset + 8;
            if (payloadStart + chunkLength + 4 > data.Length)
            {
                // 块被截断。
                return false;
            }

            var type = data.Slice(offset + 4, 4);
            var payload = data.Slice(payloadStart, chunkLength);

            // 块校验和：类型 + 数据一起算。
            var expectedCrc = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(payloadStart + chunkLength, 4));
            if (Crc32(data.Slice(offset + 4, chunkLength + 4)) != expectedCrc)
            {
                return false;
            }

            if (type.SequenceEqual("IHDR"u8))
            {
                if (sawHeader || chunkLength != 13)
                {
                    return false;
                }

                width = (int)BinaryPrimitives.ReadUInt32BigEndian(payload[..4]);
                height = (int)BinaryPrimitives.ReadUInt32BigEndian(payload.Slice(4, 4));
                bitDepth = payload[8];
                colorType = payload[9];
                interlace = payload[12];

                if (width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension)
                {
                    return false;
                }

                if (!IsValidPngColorType(bitDepth, colorType) || interlace is not (0 or 1))
                {
                    return false;
                }

                sawHeader = true;
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                if (!sawHeader || sawEnd)
                {
                    return false;
                }

                idat.Write(payload);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                if (chunkLength != 0)
                {
                    return false;
                }

                sawEnd = true;
                break;
            }

            offset = payloadStart + chunkLength + 4;
        }

        if (!sawHeader || !sawEnd || idat.Length == 0)
        {
            return false;
        }

        if (!TryInflate(idat.ToArray(), out var raw))
        {
            return false;
        }

        if (interlace == 1)
        {
            // 隔行扫描的原始长度要按七趟分别算，这里只确认解出来的数据不是空的。
            return raw.Length > 0;
        }

        var channels = PngChannels(colorType);
        var rowBytes = (width * channels * bitDepth + 7) / 8;
        return raw.Length == height * (rowBytes + 1);
    }

    private static bool IsValidPngColorType(int bitDepth, int colorType) => colorType switch
    {
        0 => bitDepth is 1 or 2 or 4 or 8 or 16,
        2 => bitDepth is 8 or 16,
        3 => bitDepth is 1 or 2 or 4 or 8,
        4 => bitDepth is 8 or 16,
        6 => bitDepth is 8 or 16,
        _ => false
    };

    private static int PngChannels(int colorType) => colorType switch
    {
        0 => 1,
        2 => 3,
        3 => 1,
        4 => 2,
        6 => 4,
        _ => 0
    };

    private static bool IsJpegDecodable(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
        {
            return false;
        }

        var offset = 2;
        var sawFrame = false;

        while (offset + 1 < data.Length)
        {
            if (data[offset] != 0xFF)
            {
                return false;
            }

            var marker = data[offset + 1];
            if (marker == 0xFF)
            {
                // 标记前允许填充字节。
                offset++;
                continue;
            }

            offset += 2;

            if (marker == 0xD9)
            {
                // 结束标记：必须已经见过帧头和扫描数据。
                return false;
            }

            if (marker is 0x01 or 0xD0 or 0xD1 or 0xD2 or 0xD3 or 0xD4 or 0xD5 or 0xD6 or 0xD7)
            {
                continue;
            }

            if (offset + 2 > data.Length)
            {
                return false;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));
            if (length < 2 || offset + length > data.Length)
            {
                return false;
            }

            var payload = data.Slice(offset + 2, length - 2);

            if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
            {
                if (payload.Length < 5)
                {
                    return false;
                }

                var height = BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(1, 2));
                var width = BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(3, 2));
                if (width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension)
                {
                    return false;
                }

                sawFrame = true;
            }
            else if (marker == 0xDA)
            {
                // 扫描开始：后面是熵编码数据，文件必须以 EOI 收尾。
                if (!sawFrame)
                {
                    return false;
                }

                return EndsWithEndOfImage(data);
            }

            offset += length;
        }

        return false;
    }

    private static bool EndsWithEndOfImage(ReadOnlySpan<byte> data)
    {
        // 允许结尾有几个填充字节，往回最多找 16 字节。
        var limit = Math.Max(0, data.Length - 16);
        for (var index = data.Length - 2; index >= limit; index--)
        {
            if (data[index] == 0xFF && data[index + 1] == 0xD9)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWebpDecodable(ReadOnlySpan<byte> data)
    {
        if (data.Length < 16 || !data[..4].SequenceEqual("RIFF"u8) || !data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return false;
        }

        var declared = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
        if (declared + 8 > data.Length)
        {
            // RIFF 声明的长度超过实际文件：被截断。
            return false;
        }

        var offset = 12;
        while (offset + 8 <= data.Length)
        {
            var fourCc = data.Slice(offset, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
            var payloadStart = offset + 8;
            if (size > int.MaxValue || payloadStart + size > data.Length)
            {
                return false;
            }

            var payload = data.Slice(payloadStart, (int)size);

            if (fourCc.SequenceEqual("VP8 "u8))
            {
                // 有损：3 字节帧标记后是起始码 9D 01 2A，再是 14 位宽高。
                if (payload.Length < 10 || payload[3] != 0x9D || payload[4] != 0x01 || payload[5] != 0x2A)
                {
                    return false;
                }

                var width = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(6, 2)) & 0x3FFF;
                var height = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(8, 2)) & 0x3FFF;
                return width > 0 && height > 0 && width <= MaxDimension && height <= MaxDimension;
            }

            if (fourCc.SequenceEqual("VP8L"u8))
            {
                if (payload.Length < 5 || payload[0] != 0x2F)
                {
                    return false;
                }

                var bits = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(1, 4));
                var width = (int)(bits & 0x3FFF) + 1;
                var height = (int)((bits >> 14) & 0x3FFF) + 1;
                return width <= MaxDimension && height <= MaxDimension;
            }

            // 块按偶数字节对齐；VP8X 只是容器，后面必须还有真正的图像块。
            offset = payloadStart + (int)size + ((int)size & 1);
        }

        return false;
    }

    private static bool TryInflate(byte[] compressed, out byte[] raw)
    {
        raw = [];

        try
        {
            using var input = new MemoryStream(compressed);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[8192];

            int read;
            while ((read = zlib.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > MaxDecodedBytes)
                {
                    return false;
                }

                output.Write(buffer, 0, read);
            }

            raw = output.ToArray();
            return raw.Length > 0;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
