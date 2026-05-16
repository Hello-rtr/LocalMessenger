using Client_My_Messenger.Models;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Client_My_Messenger.Helpers
{
    public static class AvatarCache
    {
        private static readonly string AvatarFolder;
        private static readonly HttpClient _http = new HttpClient();

        static AvatarCache()
        {
            var settings = AppSettings.Load();
            AvatarFolder = Path.Combine(settings.DownloadFolder, "Avatars");
            try
            {
                if (!Directory.Exists(AvatarFolder))
                    Directory.CreateDirectory(AvatarFolder);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AvatarCache: Не удалось создать папку {AvatarFolder}: {ex.Message}");
            }
        }

        public static string GetAvatarPath(int avatarImageId)
        {
            string localPath = null;
            try
            {
                string extension = ".jpg";
                var infoResponse = _http.GetAsync($"http://localhost:812/api/files/{avatarImageId}/info").Result;
                if (infoResponse.IsSuccessStatusCode)
                {
                    var infoJson = infoResponse.Content.ReadAsStringAsync().Result;
                    var info = JsonSerializer.Deserialize<FileInform>(infoJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (info != null && !string.IsNullOrEmpty(info.FileName))
                    {
                        extension = Path.GetExtension(info.FileName);
                        if (string.IsNullOrEmpty(extension)) extension = ".jpg";
                    }
                }
                localPath = Path.Combine(AvatarFolder, $"avatar_{avatarImageId}{extension}");

                if (!File.Exists(localPath))
                {
                    Debug.WriteLine($"AvatarCache: Скачиваем аватар {avatarImageId} -> {localPath}");
                    var bytes = _http.GetByteArrayAsync($"http://localhost:812/api/files/{avatarImageId}").Result;
                    File.WriteAllBytes(localPath, bytes);
                    Debug.WriteLine($"AvatarCache: Аватар сохранён, размер {bytes.Length} байт");
                }
                return localPath;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AvatarCache: Ошибка для ID {avatarImageId}: {ex.Message}");
                if (localPath != null && File.Exists(localPath))
                    return localPath;
                return null;
            }
        }

        public static async Task<string> GetAvatarPathAsync(int avatarImageId)
        {
            string localPath = null;
            try
            {
                string extension = ".jpg";
                var infoResponse = await _http.GetAsync($"http://localhost:812/api/files/{avatarImageId}/info");
                if (infoResponse.IsSuccessStatusCode)
                {
                    var infoJson = await infoResponse.Content.ReadAsStringAsync();
                    var info = JsonSerializer.Deserialize<FileInform>(infoJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (info != null && !string.IsNullOrEmpty(info.FileName))
                    {
                        extension = Path.GetExtension(info.FileName);
                        if (string.IsNullOrEmpty(extension)) extension = ".jpg";
                    }
                }
                localPath = Path.Combine(AvatarFolder, $"avatar_{avatarImageId}{extension}");

                if (!File.Exists(localPath))
                {
                    Debug.WriteLine($"AvatarCache: Скачиваем аватар {avatarImageId} -> {localPath}");
                    var bytes = await _http.GetByteArrayAsync($"http://localhost:812/api/files/{avatarImageId}");
                    await File.WriteAllBytesAsync(localPath, bytes);
                    Debug.WriteLine($"AvatarCache: Аватар сохранён, размер {bytes.Length} байт");
                }
                return localPath;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AvatarCache: Ошибка для ID {avatarImageId}: {ex.Message}");
                if (localPath != null && File.Exists(localPath))
                    return localPath;
                return null;
            }
        }
    }
}