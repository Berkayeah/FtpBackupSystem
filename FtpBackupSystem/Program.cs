using System;
using System.IO;
using System.Net;
using System.Collections.Concurrent;

namespace FtpBackupSystem
{
    class Program
    {
        static string folderToWatch = "/Users/beko/Desktop/YedeklenecekKlasor";
        static string ftpUrl = "ftp://ftp.dlptest.com/";
        static string ftpUsername = "dlpuser";
        static string ftpPassword = "rNrKYTX9g7z3RgJRmxWuGHbeu";

        static ConcurrentDictionary<string, DateTime> lastProcessed = new ConcurrentDictionary<string, DateTime>();
        static TimeSpan debounceDuration = TimeSpan.FromSeconds(2);

        static void Main(string[] args)
        {
            Console.WriteLine("İzlenen klasör: " + folderToWatch);

            FileSystemWatcher watcher = new FileSystemWatcher(folderToWatch);
            watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
            watcher.IncludeSubdirectories = false;

            watcher.Created += OnCreated;
            watcher.Changed += OnChanged;
            watcher.Deleted += OnDeleted;

            watcher.EnableRaisingEvents = true;

            Console.WriteLine("Program çalışıyor. Çıkmak için Enter'a basın.");
            Console.ReadLine();
        }

        static void OnCreated(object sender, FileSystemEventArgs e)
        {
            if (IsTemporaryFile(e.Name) || IsDuplicateEvent(e.FullPath)) return;

            Console.WriteLine($"[!] Oluşturma işlemi algılandı: {e.FullPath}");
            TryUpload(e.FullPath);
        }

        static void OnChanged(object sender, FileSystemEventArgs e)
        {
            if (IsTemporaryFile(e.Name) || IsDuplicateEvent(e.FullPath)) return;

            Console.WriteLine($"[!] Değişim işlemi algılandı: {e.FullPath}");
            TryUpload(e.FullPath);
        }

        static void OnDeleted(object sender, FileSystemEventArgs e)
        {
            if (IsTemporaryFile(e.Name) || IsDuplicateEvent(e.FullPath)) return;

            Console.WriteLine($"[!] Silme işlemi algılandı: {e.Name}");
            TryDeleteFromFtp(e.Name);
        }

        static void TryUpload(string filePath)
        {
            try
            {
                UploadToFtp(filePath);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FTP yükleme hatası: " + ex.Message);
            }
        }

        static void TryDeleteFromFtp(string fileName)
        {
            try
            {
                DeleteFromFtp(fileName);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FTP silme hatası: " + ex.Message);
            }
        }

        static void UploadToFtp(string filePath)
        {
            string fileName = Path.GetFileName(filePath);
            string uri = ftpUrl + fileName;

            FtpWebRequest request = (FtpWebRequest)WebRequest.Create(uri);
            request.Method = WebRequestMethods.Ftp.UploadFile;
            request.Credentials = new NetworkCredential(ftpUsername, ftpPassword);
            request.UsePassive = false;
            request.UseBinary = true;
            request.KeepAlive = false;

            byte[] fileContents = File.ReadAllBytes(filePath);
            request.ContentLength = fileContents.Length;

            using (Stream requestStream = request.GetRequestStream())
            {
                requestStream.Write(fileContents, 0, fileContents.Length);
            }

            using (FtpWebResponse response = (FtpWebResponse)request.GetResponse())
            {
                Console.WriteLine($"[✓] Yüklendi: {fileName} ({response.StatusDescription.Trim()})");
            }
        }

        static void DeleteFromFtp(string fileName)
        {
            string uri = ftpUrl + fileName;

            FtpWebRequest request = (FtpWebRequest)WebRequest.Create(uri);
            request.Method = WebRequestMethods.Ftp.DeleteFile;
            request.Credentials = new NetworkCredential(ftpUsername, ftpPassword);
            request.UsePassive = false;
            request.UseBinary = true;
            request.KeepAlive = false;

            using (FtpWebResponse response = (FtpWebResponse)request.GetResponse())
            {
                Console.WriteLine($"[✓] Silindi: {fileName} ({response.StatusDescription.Trim()})");
            }
        }

        static bool IsTemporaryFile(string fileName)
        {
            return fileName.StartsWith(".") || fileName.EndsWith(".tmp") || fileName.Contains("~") || fileName.Contains(".sb-");
        }

        static bool IsDuplicateEvent(string filePath)
        {
            var now = DateTime.Now;

            if (lastProcessed.TryGetValue(filePath, out DateTime lastTime))
            {
                if ((now - lastTime) < debounceDuration)
                {
                    return true;
                }
            }

            lastProcessed[filePath] = now;
            return false;
        }
    }
}
