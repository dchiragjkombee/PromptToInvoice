using System.Buffers.Binary;

namespace PromptToInvoice.Application.Profiles;

/// <summary>
/// Reads the size in pixels of a PNG or JPG and checks that the file is complete (PROF-05).
/// It walks through the parts of the file but does not decode the colors.
/// </summary>
internal static class PictureSize
{
    /// <summary>Returns null when the file is damaged or cut off.</summary>
    public static (int Width, int Height)? OfPng(ReadOnlySpan<byte> file)
    {
        (int, int)? size = null;
        var hasPixels = false;

        // After the 8-byte signature: parts of length (4 bytes), name (4), content and checksum (4).
        var rest = file[8..];
        while (rest.Length >= 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(rest);
            var name = rest.Slice(4, 4);
            if (length > rest.Length - 12)
            {
                return null;
            }

            if (size is null)
            {
                // The header is always the first part.
                if (!name.SequenceEqual("IHDR"u8) || length != 13)
                {
                    return null;
                }
                size = Size(BinaryPrimitives.ReadUInt32BigEndian(rest[8..]), BinaryPrimitives.ReadUInt32BigEndian(rest[12..]));
                if (size is null)
                {
                    return null;
                }
            }
            else if (name.SequenceEqual("IDAT"u8))
            {
                hasPixels = true;
            }
            else if (name.SequenceEqual("IEND"u8))
            {
                return hasPixels ? size : null;
            }
            rest = rest[(12 + (int)length)..];
        }
        return null;
    }

    /// <summary>Returns null when the file is damaged or cut off.</summary>
    public static (int Width, int Height)? OfJpg(ReadOnlySpan<byte> file)
    {
        (int, int)? size = null;

        // After the 2-byte start: parts of 0xFF, type (1 byte), length (2, counts itself) and content.
        var rest = file[2..];
        while (rest.Length >= 4 && rest[0] == 0xFF)
        {
            var type = rest[1];
            if (type == 0xFF) // filler
            {
                rest = rest[1..];
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(rest[2..]);
            if (length < 2 || length > rest.Length - 2)
            {
                return null;
            }

            // C0 to CF hold the size, except C4, C8 and CC, which are tables.
            if (type is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (length < 7)
                {
                    return null;
                }
                size = Size(BinaryPrimitives.ReadUInt16BigEndian(rest[7..]), BinaryPrimitives.ReadUInt16BigEndian(rest[5..]));
            }
            rest = rest[(2 + length)..];

            if (type == 0xDA)
            {
                // The pixels follow, up to the end mark.
                return rest.IndexOf<byte>([0xFF, 0xD9]) > 0 ? size : null;
            }
        }
        return null;
    }

    private static (int, int)? Size(uint width, uint height) =>
        width is > 0 and <= int.MaxValue && height is > 0 and <= int.MaxValue ? ((int)width, (int)height) : null;
}
