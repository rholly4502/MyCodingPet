using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Atomic JSON persistence with cross-process mutex locking, unique temp files,
    /// corrupt-file backup (.bak), schema migration, gentle offline decay, and non-throwing error logging.
    /// </summary>
    public sealed class PetStateStorage
    {
        private const string StateFileMutexName = @"Local\MyCodingPet.StateFileLock";
        private const int MutexTimeoutMs = 2000;

        private readonly string _stateFilePath;
        private readonly IClock _clock;
        private readonly Action<string>? _errorLogger;

        public PetStateStorage(string stateFilePath, IClock? clock = null, Action<string>? errorLogger = null)
        {
            _stateFilePath = stateFilePath ?? throw new ArgumentNullException(nameof(stateFilePath));
            _clock = clock ?? new SystemClock();
            _errorLogger = errorLogger;
        }

        internal static void ExecuteWithFileLock(Action action)
        {
            Mutex? mutex = null;
            var acquired = false;
            try
            {
                try
                {
                    mutex = new Mutex(false, StateFileMutexName);
                    try
                    {
                        acquired = mutex.WaitOne(MutexTimeoutMs);
                    }
                    catch (AbandonedMutexException)
                    {
                        // Previous holder exited without releasing; we now own the mutex.
                        acquired = true;
                    }
                }
                catch
                {
                    // Fall back to unlocked execution if OS mutex cannot be created/opened.
                }

                action();
            }
            finally
            {
                if (acquired && mutex != null)
                {
                    try
                    {
                        mutex.ReleaseMutex();
                    }
                    catch
                    {
                        // Ignore release errors.
                    }
                }

                mutex?.Dispose();
            }
        }

        public PetState Load()
        {
            PetState? result = null;
            ExecuteWithFileLock(() =>
            {
                try
                {
                    if (!File.Exists(_stateFilePath))
                    {
                        result = new PetState();
                        return;
                    }

                    using var stream = new FileStream(_stateFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    var serializer = new DataContractJsonSerializer(typeof(PetState));
                    if (serializer.ReadObject(stream) is PetState state)
                    {
                        state.MigrateIfNeeded();
                        state.ApplyOfflineDecay(_clock.UtcNow);
                        state.ClampStats();
                        result = state;
                    }
                }
                catch (Exception ex)
                {
                    BackupCorruptFile();
                    _errorLogger?.Invoke($"Load failed ({ex.GetType().Name}): {ex.Message}");
                }
            });

            return result ?? new PetState();
        }

        public void Save(PetState state)
        {
            if (state == null) return;

            var tempPath = _stateFilePath + "." + Process.GetCurrentProcess().Id + "." + Guid.NewGuid().ToString("N") + ".tmp";
            ExecuteWithFileLock(() =>
            {
                try
                {
                    state.SchemaVersion = PetState.CurrentSchemaVersion;
                    state.LastSavedUtc = _clock.UtcNow.ToString("O", CultureInfo.InvariantCulture);
                    state.ClampStats();

                    var dir = Path.GetDirectoryName(_stateFilePath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(PetState));
                        serializer.WriteObject(stream, state);
                        stream.Flush();
                    }

                    if (File.Exists(_stateFilePath))
                    {
                        try
                        {
                            File.Replace(tempPath, _stateFilePath, null);
                        }
                        catch (PlatformNotSupportedException)
                        {
                            File.Delete(_stateFilePath);
                            File.Move(tempPath, _stateFilePath);
                        }
                        catch (IOException)
                        {
                            File.Delete(_stateFilePath);
                            File.Move(tempPath, _stateFilePath);
                        }
                    }
                    else
                    {
                        File.Move(tempPath, _stateFilePath);
                    }
                }
                catch (Exception ex)
                {
                    _errorLogger?.Invoke($"Save failed ({ex.GetType().Name}): {ex.Message}");
                }
                finally
                {
                    try
                    {
                        if (File.Exists(tempPath))
                        {
                            File.Delete(tempPath);
                        }
                    }
                    catch
                    {
                        // Ignore cleanup errors.
                    }
                }
            });
        }

        private void BackupCorruptFile()
        {
            try
            {
                if (File.Exists(_stateFilePath))
                {
                    File.Copy(_stateFilePath, _stateFilePath + ".bak", overwrite: true);
                }
            }
            catch
            {
                // Ignore backup errors so Visual Studio UI is never disrupted.
            }
        }
    }

    public static class PetStateService
    {
        private const long MaxLogBytes = 64 * 1024;

        private static readonly string StateDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyCodingPet");

        private static readonly string StateFilePath = Path.Combine(StateDirectory, "pet-state.json");
        private static readonly string LogFilePath = Path.Combine(StateDirectory, "mycodingpet.log");

        public static Action<string>? ExternalErrorLogger { get; set; }

        public static PetState Load(IClock? clock = null)
        {
            return new PetStateStorage(StateFilePath, clock, LogError).Load();
        }

        public static void Save(PetState state, IClock? clock = null)
        {
            new PetStateStorage(StateFilePath, clock, LogError).Save(state);
        }

        public static bool ExportToFile(PetState state, string destinationPath, IClock? clock = null)
        {
            if (state == null || string.IsNullOrWhiteSpace(destinationPath)) return false;
            try
            {
                new PetStateStorage(destinationPath, clock, LogError).Save(state);
                return File.Exists(destinationPath);
            }
            catch
            {
                return false;
            }
        }

        public static PetState? ImportFromFile(string sourcePath, IClock? clock = null)
        {
            if (string.IsNullOrWhiteSpace(sourcePath)) return null;
            PetState? result = null;
            PetStateStorage.ExecuteWithFileLock(() =>
            {
                if (!File.Exists(sourcePath)) return;
                try
                {
                    using var stream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    var serializer = new DataContractJsonSerializer(typeof(PetState));
                    if (serializer.ReadObject(stream) is PetState imported)
                    {
                        imported.MigrateIfNeeded();
                        imported.ClampStats();
                        result = imported;
                    }
                }
                catch (Exception ex)
                {
                    LogError($"Import failed ({ex.GetType().Name}): {ex.Message}");
                }
            });
            return result;
        }

        private static void LogError(string message)
        {
            try
            {
                ExternalErrorLogger?.Invoke(message);
            }
            catch
            {
                // Ignore external logger errors.
            }

            try
            {
                Directory.CreateDirectory(StateDirectory);
                if (File.Exists(LogFilePath) && new FileInfo(LogFilePath).Length > MaxLogBytes)
                {
                    File.Delete(LogFilePath);
                }

                var line = $"[{DateTime.UtcNow:O}] {message}{Environment.NewLine}";
                File.AppendAllText(LogFilePath, line, Encoding.UTF8);
            }
            catch
            {
                // Never throw from error logging.
            }
        }
    }
}
