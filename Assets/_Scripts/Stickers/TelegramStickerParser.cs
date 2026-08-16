using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

public static class TelegramStickerParser
{
    /// <summary>
    /// آرایه بایت‌های TGS را می‌گیرد و رشته JSON انیمیشن را برمی‌گرداند
    /// </summary>
    public static string ExtractJson(byte[] tgsData)
    {
        if (tgsData == null || tgsData.Length == 0) return null;

        // خواندن بایت‌ها از مموری به جای فایل فیزیکی
        using (MemoryStream memoryStream = new MemoryStream(tgsData))
        using (GZipStream gzipStream = new GZipStream(memoryStream, CompressionMode.Decompress))
        using (StreamReader reader = new StreamReader(gzipStream, Encoding.UTF8))
        {
            return reader.ReadToEnd();
        }
    }
}