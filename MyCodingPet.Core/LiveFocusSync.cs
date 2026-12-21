using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Cross-process live Focus session snapshot shared between MyCodingPet Visual Studio VSIX
    /// and MyCodingPet.Desktop via %LocalAppData%\MyCodingPet\focus-live.json.
    /// </summary>
    [DataContract]
    public sealed class LiveFocusRecord
    {
        [DataMember] public int Phase { get; set; } = (int)FocusPhase.Idle;
        [DataMember] public string PhaseStartedUtc { get; set; } = string.Empty;
        [DataMember] public string PhaseEndsUtc { get; set; } = string.Empty;
        [DataMember] public int TotalSeconds { get; set; }
        [DataMember] public int RemainingWhenPaused { get; set; }
        [DataMember] public int ActiveWorkMinutes { get; set; } = 25;
        [DataMember] public int ActiveBreakMinutes { get; set; } = 5;
        [DataMember] public string Intention { get; set; } = string.Empty;
        [DataMember] public int OwnerProcessId { get; set; }
        [DataMember] public string UpdatedUtc { get; set; } = string.Empty;
    }

    public static class LiveFocusSyncStorage
    {
        public const string FileName = "focus-live.json";
        private const string MutexName = @"Local\MyCodingPet.FocusLiveLock";
        private const int MutexTimeoutMs = 1500;

        public static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCodingPet",
            FileName);

        public static LiveFocusRecord? Read(string? path = null)
        {
            var target = string.IsNullOrWhiteSpace(path) ? DefaultPath : path!;
            Mutex? mutex = null;
            var hasLock = false;
            try
            {
                try
                {
                    mutex = new Mutex(false, MutexName);
                    hasLock = mutex.WaitOne(MutexTimeoutMs);
                }
                catch (AbandonedMutexException)
                {
                    hasLock = true;
                }
                catch
                {
                    // Continue best-effort if named mutex cannot be opened.
                }

                if (!File.Exists(target))
                {
                    return null;
                }

                using var stream = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var serializer = new DataContractJsonSerializer(typeof(LiveFocusRecord));
                return serializer.ReadObject(stream) as LiveFocusRecord;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hasLock && mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
                mutex?.Dispose();
            }
        }

        public static bool Write(LiveFocusRecord record, string? path = null)
        {
            if (record == null) return false;
            var target = string.IsNullOrWhiteSpace(path) ? DefaultPath : path!;
            var dir = Path.GetDirectoryName(target);
            string? tempPath = null;
            Mutex? mutex = null;
            var hasLock = false;
            try
            {
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                try
                {
                    mutex = new Mutex(false, MutexName);
                    hasLock = mutex.WaitOne(MutexTimeoutMs);
                }
                catch (AbandonedMutexException)
                {
                    hasLock = true;
                }
                catch
                {
                    // Continue best-effort if named mutex cannot be opened.
                }

                tempPath = $"{target}.{Process.GetCurrentProcess().Id}.{Guid.NewGuid():N}.tmp";
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var serializer = new DataContractJsonSerializer(typeof(LiveFocusRecord));
                    serializer.WriteObject(stream, record);
                    stream.Flush();
                }

                if (File.Exists(target))
                {
                    File.Replace(tempPath, target, destinationBackupFileName: null, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, target);
                }
                tempPath = null;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempPath))
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                }
                if (hasLock && mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
                mutex?.Dispose();
            }
        }
    }
}
