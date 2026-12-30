// Copia, actualiza y quita MediaRibbon.bundle. Sin interfaz, para poder probarlo aparte.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace MediaRibbon.Setup
{
    internal static class Installer
    {
        private const string OldSuffix = ".viejo";

        /// <summary>Carpeta de complementos del usuario: AutoCAD carga sola lo que hay en ella.</summary>
        public static string DefaultTarget => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Autodesk", "ApplicationPlugins", "MediaRibbon.bundle");

        /// <summary>Versión instalada, o null si no lo está.</summary>
        public static string InstalledVersion(string target)
        {
            string xml = Path.Combine(target, "PackageContents.xml");
            if (!File.Exists(xml)) return null;
            Match m = Regex.Match(File.ReadAllText(xml), "AppVersion=\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : "?";
        }

        /// <summary>
        /// Instala o actualiza. Devuelve true si AutoCAD tenía cargada la versión anterior:
        /// seguirá con ella hasta que se reinicie.
        /// </summary>
        public static bool Install(Stream bundleZip, string target)
        {
            // Primero se extrae completo a una carpeta temporal: si falla, lo instalado no se toca.
            string temp = Path.Combine(Path.GetTempPath(), "MediaRibbon-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var zip = new ZipArchive(bundleZip, ZipArchiveMode.Read)) Extract(zip, temp);
                if (!File.Exists(Path.Combine(temp, "PackageContents.xml")))
                    throw new InvalidDataException("El instalador está incompleto. Descárgalo de nuevo.");

                bool inUse = false;
                Directory.CreateDirectory(target);
                DeleteOld(target);
                var files = new List<string>(Directory.GetFiles(temp, "*", SearchOption.AllDirectories));
                // El manifiesto al final: AutoCAD abierto solo debe ver el paquete cuando ya está completo.
                files.Sort((a, b) => IsManifest(a).CompareTo(IsManifest(b)));
                foreach (string file in files)
                {
                    string dest = Path.Combine(target, file.Substring(temp.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    inUse |= Replace(file, dest);
                }
                return inUse;
            }
            finally { TryDeleteDirectory(temp); }
        }

        /// <summary>Quita el complemento, que no deja datos en otro sitio.</summary>
        public static void Uninstall(string target)
        {
            if (!Directory.Exists(target)) return;
            // Se comprueba antes de borrar, para no dejar el complemento a medias.
            var programs = new List<string>(Directory.GetFiles(target, "*.dll", SearchOption.AllDirectories));
            programs.AddRange(Directory.GetFiles(target, "*.exe", SearchOption.AllDirectories));
            foreach (string file in programs)
            {
                try { using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    throw new IOException("AutoCAD está usando el complemento. Guarda tus dibujos, ciérralo y vuelve a intentarlo.");
                }
            }
            Directory.Delete(target, true);
        }

        private static int IsManifest(string file) => Path.GetFileName(file) == "PackageContents.xml" ? 1 : 0;

        private static void Extract(ZipArchive zip, string folder)
        {
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');
                if (name.EndsWith("/")) continue;
                string dest = Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using (Stream from = entry.Open())
                using (FileStream to = File.Create(dest)) from.CopyTo(to);
            }
        }

        private static bool Replace(string source, string dest)
        {
            try { File.Copy(source, dest, true); return false; }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && File.Exists(dest))
            {
                // Una DLL o un programa en uso no se puede sobrescribir, pero sí renombrar.
                string old = dest + "." + DateTime.Now.ToString("yyyyMMddHHmmss") + OldSuffix;
                File.Move(dest, old);
                try { File.Copy(source, dest); }
                catch { File.Move(old, dest); throw; }
                return true;
            }
        }

        private static void DeleteOld(string target)
        {
            foreach (string file in Directory.GetFiles(target, "*" + OldSuffix, SearchOption.AllDirectories))
            {
                try { File.Delete(file); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { /* aún en uso */ }
            }
        }

        private static void TryDeleteDirectory(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { /* temporal */ }
        }
    }
}
