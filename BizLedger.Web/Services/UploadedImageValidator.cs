namespace BizLedger.Web.Services;

public sealed record UploadedImage(byte[] Content, string Extension);

public static class UploadedImageValidator
{
    public static async Task<UploadedImage?> ReadAsync(
        IFormFile? file, long maxBytes, string fileDescription)
    {
        if (file is null)
        {
            return null;
        }

        if (file.Length <= 0 || file.Length > maxBytes)
        {
            throw new InvalidDataException(
                $"{fileDescription} must be larger than 0 bytes and no more than {maxBytes / 1024 / 1024} MB.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp"))
        {
            throw new InvalidDataException($"{fileDescription} must be a JPG, JPEG, PNG, or WEBP image.");
        }

        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer);
        var bytes = buffer.ToArray();
        if (bytes.LongLength != file.Length || !HasValidSignature(bytes, extension))
        {
            throw new InvalidDataException(
                $"{fileDescription} does not have a valid signature for its image type.");
        }

        return new UploadedImage(bytes, extension);
    }

    private static bool HasValidSignature(byte[] bytes, string extension)
    {
        if (extension == ".png")
        {
            return bytes.Length >= 24 &&
                   bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                   System.Text.Encoding.ASCII.GetString(bytes, 12, 4) == "IHDR";
        }

        if (extension == ".webp")
        {
            if (bytes.Length < 20 ||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4)) !=
                (uint)(bytes.Length - 8))
            {
                return false;
            }

            var chunkType = System.Text.Encoding.ASCII.GetString(bytes, 12, 4);
            return
                   System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" &&
                   System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP" &&
                   chunkType is "VP8 " or "VP8L" or "VP8X";
        }

        return bytes.Length >= 4 &&
               bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF &&
               bytes[^2] == 0xFF && bytes[^1] == 0xD9;
    }
}
