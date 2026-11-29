namespace BenildeTrack.Services.Tala;

// Checks a photo that arrives as base64 text. Photos live in memory only: nothing here (or after it) writes them anywhere.
public static class ImagePayload
{
    public const int MaxBytes = 2 * 1024 * 1024;

    // Base64 is about 4/3 the size of the bytes it holds. Checking the text length first avoids decoding huge input.
    private const int MaxBase64Chars = MaxBytes / 3 * 4 + 8;

    // Returns the JPEG bytes, or null with an error message for the person. The browser always sends JPEG
    // (tala.js redraws every photo as one), so anything else is rejected.
    public static byte[]? TryDecode(string? base64, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(base64) || base64.Length > MaxBase64Chars)
        {
            error = "That picture is empty or too big.";
            return null;
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            error = "That picture could not be read.";
            return null;
        }

        if (bytes.Length == 0 || bytes.Length > MaxBytes)
        {
            error = "That picture is empty or too big.";
            return null;
        }

        // A real JPEG starts with FF D8 FF.
        if (bytes.Length < 3 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[2] != 0xFF)
        {
            error = "Only JPG, PNG or WebP pictures are allowed.";
            return null;
        }

        return bytes;
    }
}
