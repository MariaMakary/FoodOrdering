namespace Admin.Web.Services;

public static class PhotoSize
{
    private const long BytesPerKilobyte = 1024;
    private const long BytesPerMegabyte = BytesPerKilobyte * BytesPerKilobyte;

    public static string Text(long bytes) => bytes >= BytesPerMegabyte && bytes % BytesPerMegabyte == 0
        ? $"{bytes / BytesPerMegabyte} MB"
        : $"{Math.Ceiling(bytes / (decimal)BytesPerKilobyte)} KB";
}
