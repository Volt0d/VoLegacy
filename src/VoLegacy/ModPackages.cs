using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using BepInEx;

namespace VoLegacy
{
    public interface ILegacyMod
    {
        void Load(string packageDirectory);
    }

    internal sealed record ModManifest(string Id, string Name, string Version, string EntryAssembly);

    internal sealed record ModPackage(string Path, ModManifest Manifest, string Error)
    {
        public string Name => Manifest?.Name ?? System.IO.Path.GetFileName(Path);
    }

    internal sealed record ModSetting(string Id, bool Enabled);

    internal static class ModPackages
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
        private static readonly Regex ValidId = new(@"^[a-z0-9][a-z0-9._-]{0,79}\z", RegexOptions.CultureInvariant);
        private static readonly Regex ReservedName = new(@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly string StateFile = Path.Combine(Paths.GameRootPath, "Mods", "load-order.json");
        private static readonly string RuntimeDir = Path.Combine(Path.GetTempPath(), "VoLegacy-" + Guid.NewGuid().ToString("N"));
        internal static readonly Dictionary<string, string> RuntimeStatus = new(StringComparer.Ordinal);

        internal static string InstalledDir => EnsureDirectory(Path.Combine(Paths.GameRootPath, "Mods"));
        internal static string InboxDir => EnsureDirectory(Path.Combine(InstalledDir, "Install"));

        private static string EnsureDirectory(string path)
        {
            Directory.CreateDirectory(path);
            return path;
        }

        internal static List<ModPackage> Scan(string directory)
        {
            var packages = new List<ModPackage>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var installed = directory == InstalledDir;
            foreach (var file in Directory.EnumerateFiles(directory, "*.legm").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    using var zip = ZipFile.OpenRead(file);
                    var manifest = ReadManifest(zip);
                    if (installed && !ids.Add(manifest.Id))
                        throw new InvalidDataException($"Duplicate mod ID: {manifest.Id}");
                    packages.Add(new ModPackage(file, manifest, null));
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                {
                    packages.Add(new ModPackage(file, null, ex.Message));
                }
            }
            return packages;
        }

        private static ModManifest ReadManifest(ZipArchive zip)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var files = new HashSet<string>(StringComparer.Ordinal);
            var filePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalSize = 0;
            if (zip.Entries.Count > 10000)
                throw new InvalidDataException("Too many files in package.");

            foreach (var entry in zip.Entries)
            {
                var directory = entry.FullName.EndsWith('/');
                var name = directory ? entry.FullName[..^1] : entry.FullName;
                foreach (var part in name.Split('/'))
                {
                    if (part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ') ||
                        part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains('\\') ||
                        part.Contains(':') || ReservedName.IsMatch(part))
                        throw new InvalidDataException("Invalid package path: " + entry.FullName);
                }
                if (!names.Add(name))
                    throw new InvalidDataException("Duplicate package path: " + name);
                if (entry.Length > 512L * 1024 * 1024 - totalSize)
                    throw new InvalidDataException("Package exceeds 512 MiB uncompressed.");
                totalSize += entry.Length;
                if (!directory)
                {
                    files.Add(name);
                    filePaths.Add(name);
                }
            }
            foreach (var name in names)
            {
                for (var slash = name.IndexOf('/'); slash >= 0; slash = name.IndexOf('/', slash + 1))
                {
                    if (filePaths.Contains(name[..slash]))
                        throw new InvalidDataException("Package path is both a file and a directory: " + name[..slash]);
                }
            }

            var manifestEntry = zip.GetEntry("manifest.json");
            if (manifestEntry == null || manifestEntry.Length > 64 * 1024)
                throw new InvalidDataException("A root manifest.json (up to 64 KiB) is required.");
            using var stream = manifestEntry.Open();
            var manifest = JsonSerializer.Deserialize<ModManifest>(stream, Json);
            if (manifest == null || !ValidId.IsMatch(manifest.Id ?? "") ||
                string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Length > 100 ||
                string.IsNullOrWhiteSpace(manifest.Version) || manifest.Version.Length > 40 ||
                manifest.Name.Any(char.IsControl) || manifest.Version.Any(char.IsControl))
                throw new InvalidDataException("Manifest needs a valid id, name and version.");
            if (!string.IsNullOrEmpty(manifest.EntryAssembly) &&
                (!manifest.EntryAssembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                 !files.Contains(manifest.EntryAssembly)))
                throw new InvalidDataException("entryAssembly must identify a DLL inside the package.");
            return manifest;
        }

        internal static List<ModSetting> ReadOrder(IEnumerable<ModPackage> packages)
        {
            var ids = packages.Where(p => p.Manifest != null).Select(p => p.Manifest.Id).ToList();
            var saved = File.Exists(StateFile)
                ? JsonSerializer.Deserialize<List<ModSetting>>(File.ReadAllText(StateFile), Json)
                : null;
            var result = new List<ModSetting>();
            foreach (var setting in saved ?? new List<ModSetting>())
            {
                if (setting != null && ids.Remove(setting.Id)) result.Add(setting);
            }
            result.AddRange(ids.Select(id => new ModSetting(id, false)));
            return result;
        }

        internal static void SaveOrder(List<ModSetting> settings)
        {
            var temporary = StateFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Json));
                File.Move(temporary, StateFile, true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        internal static void Install(ModPackage package)
        {
            var temporary = Path.Combine(InstalledDir, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.Copy(package.Path, temporary);
                ModManifest manifest;
                using (var zip = ZipFile.OpenRead(temporary)) manifest = ReadManifest(zip);
                var installed = Scan(InstalledDir);
                if (installed.Any(p => p.Manifest?.Id == manifest.Id))
                    throw new IOException("A mod with this ID is already installed.");
                SaveOrder(ReadOrder(installed));
                File.Move(temporary, Path.Combine(InstalledDir, manifest.Id + ".legm"));
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        internal static void LoadEnabled()
        {
            var packages = Scan(InstalledDir);
            var byId = packages.Where(p => p.Manifest != null).ToDictionary(p => p.Manifest.Id);
            foreach (var invalid in packages.Where(p => p.Error != null))
                Plugin.Logger.LogWarning($"{invalid.Name}: {invalid.Error}");
            var enabled = ReadOrder(packages).Where(setting => setting.Enabled).ToList();
            if (enabled.Count == 0) return;
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                try { if (Directory.Exists(RuntimeDir)) Directory.Delete(RuntimeDir, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            };

            foreach (var setting in enabled)
            {
                var package = byId[setting.Id];
                try
                {
                    var dir = EnsureDirectory(Path.Combine(RuntimeDir, setting.Id));
                    using var zip = ZipFile.OpenRead(package.Path);
                    var manifest = ReadManifest(zip);
                    if (manifest.Id != setting.Id) throw new InvalidDataException("The mod ID changed while loading.");
                    zip.ExtractToDirectory(dir);
                    if (!string.IsNullOrEmpty(manifest.EntryAssembly))
                    {
                        var entry = Path.Combine(dir, manifest.EntryAssembly);
                        var context = new ModLoadContext(Path.GetDirectoryName(entry));
                        var assembly = context.LoadModule(entry);
                        var type = assembly.GetTypes().SingleOrDefault(t =>
                            t.IsPublic && !t.IsAbstract && typeof(ILegacyMod).IsAssignableFrom(t));
                        if (type == null) throw new InvalidDataException("Expected one public ILegacyMod implementation.");
                        ((ILegacyMod)Activator.CreateInstance(type)).Load(dir);
                    }
                    RuntimeStatus[setting.Id] = "Loaded";
                    Plugin.Logger.LogInfo($"Loaded .legm: {manifest.Id} {manifest.Version}");
                }
                catch (Exception ex)
                {
                    RuntimeStatus[setting.Id] = "Load failed (see log)";
                    Plugin.Logger.LogError($"Could not load .legm '{setting.Id}': {ex}");
                }
            }
        }

        private sealed class ModLoadContext : AssemblyLoadContext
        {
            private readonly string _directory;

            internal ModLoadContext(string directory) => _directory = directory;

            internal Assembly LoadModule(string path)
            {
                using var stream = File.OpenRead(path);
                return LoadFromStream(stream);
            }

            protected override Assembly Load(AssemblyName name)
            {
                var shared = Default.Assemblies.Concat(new[] { typeof(ILegacyMod).Assembly })
                    .FirstOrDefault(a => AssemblyName.ReferenceMatchesDefinition(name, a.GetName()));
                if (shared != null) return shared;
                if (name.Name == null || name.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                var path = Path.Combine(_directory, name.Name + ".dll");
                return File.Exists(path) ? LoadModule(path) : null;
            }
        }
    }
}
