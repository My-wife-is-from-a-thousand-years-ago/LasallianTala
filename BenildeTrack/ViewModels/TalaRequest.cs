namespace BenildeTrack.ViewModels;

// The JSON the chat box sends to Tala.
public class TalaRequest
{
    public string Question { get; set; } = "";
}

// A question with a photo. The photo is JPEG text (base64) made by tala.js; the server never saves it.
public class TalaImageRequest
{
    public string Question { get; set; } = ""; // optional
    public string ImageBase64 { get; set; } = "";
}
