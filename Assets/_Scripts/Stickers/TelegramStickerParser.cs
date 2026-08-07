using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

public static class TelegramStickerParser
{
    /// <summary>
    /// مسیر فایل TGS را می‌گیرد و رشته JSON انیمیشن را برمی‌گرداند
    /// </summary>
    public static string ExtractJson(string tgsFilePath)
    {
        if (!File.Exists(tgsFilePath))
        {
            Debug.LogError($"فایل استیکر در مسیر زیر پیدا نشد: {tgsFilePath}");
            return null;
        }

        // باز کردن فایل فشرده و استخراج متن JSON
        using (FileStream fileStream = new FileStream(tgsFilePath, FileMode.Open, FileAccess.Read))
        using (GZipStream gzipStream = new GZipStream(fileStream, CompressionMode.Decompress))
        using (StreamReader reader = new StreamReader(gzipStream, Encoding.UTF8))
        {
            return reader.ReadToEnd();
        }
    }
}