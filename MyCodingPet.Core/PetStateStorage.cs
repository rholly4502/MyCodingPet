using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Atomic JSON persistence with corrupt-file backup (.bak), schema migration,
    /// gentle offline decay, and non-throwing error logging.
    /// </summary>
    public sealed class PetStateStorage
    {
        private readonly string _stateFilePath;
        private readonly IClock _clock;
        private readonly Action<string>? _errorLogger;

        public PetStateStorage(string stateFilePath, IClock? clock = null, Action<string>? errorLogger = null)
        {
            _stateFilePath = stateFilePath ?? throw new ArgumentNullException(nameof(stateFilePath));
            _clock = clock ?? new SystemClock();
            _errorLogger = errorLogger;
        }

        public PetState Load()
        {
            try
            {
                if (!File.Exists(_stateFilePath))
                {
                    return new PetState();
                }

                using var stream = File.OpenRead(_stateFilePath);
                var serializer = new DataContractJsonSerializer(typeof(PetState));
                if (serializer.ReadObject(stream) is PetState state)
                {
                    state.MigrateIfNeeded();
                    state.ApplyOfflineDecay(_clock.UtcNow);
                    state.ClampStats();
                    return state;
                }
            }
            catch (Exception ex)
            {
                BackupCorruptFile();
                _errorLogger?.Invoke($"Load failed ({ex.GetType().Name}): {ex.Message}");
            }

            return new PetState();
        }

        public void Save(PetState state)
        {
            if (state == null) return;

            var tempPath = _stateFilePath + ".tmp";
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

                using (var stream = File.Create(tempPath))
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
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath)) return null;
            try
            {
                using var stream = File.OpenRead(sourcePath);
                var serializer = new DataContractJsonSerializer(typeof(PetState));
                if (serializer.ReadObject(stream) is PetState imported)
                {
                    imported.MigrateIfNeeded();
                    imported.ClampStats();
                    return imported;
                }
            }
            catch (Exception ex)
            {
                LogError($"Import failed ({ex.GetType().Name}): {ex.Message}");
            }
            return null;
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
