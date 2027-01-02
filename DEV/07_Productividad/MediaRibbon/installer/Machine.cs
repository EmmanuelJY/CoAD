// Lo que hay en el equipo: versiones de AutoCAD, si está abierto y si Windows es compatible.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;

namespace MediaRibbon.Setup
{
    internal static class Machine
    {
        /// <summary>Productos compatibles instalados, por ejemplo "Autodesk AutoCAD 2027 - English".</summary>
        public static List<string> Products()
        {
            var found = new List<string>();
            foreach (KeyValuePair<string, string> release in new Dictionary<string, string> { ["R25.1"] = "2026", ["R26.0"] = "2027" })
            {
                using (RegistryKey root = Open(RegistryHive.LocalMachine, @"SOFTWARE\Autodesk\AutoCAD\" + release.Key))
                {
                    if (root == null) continue;
                    int before = found.Count;
                    foreach (string id in root.GetSubKeyNames())
                    {
                        if (!id.StartsWith("ACAD-", StringComparison.OrdinalIgnoreCase)) continue;
                        using (RegistryKey product = root.OpenSubKey(id))
                        {
                            string name = product?.GetValue("ProductName") as string;
                            if (!string.IsNullOrWhiteSpace(name) && !found.Contains(name)) found.Add(name);
                        }
                    }
                    if (found.Count == before) found.Add("AutoCAD " + release.Value);
                }
            }
            return found;
        }

        public static bool IsAutoCadRunning()
        {
            Process[] all = Process.GetProcessesByName("acad");
            foreach (Process p in all) p.Dispose();
            return all.Length > 0;
        }

        /// <summary>Los controles multimedia de Windows existen desde Windows 10 1809.</summary>
        public static bool HasMediaControls() => Environment.OSVersion.Version >= new Version(10, 0, 17763);

        private static RegistryKey Open(RegistryHive hive, string path)
        {
            try { return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64).OpenSubKey(path); }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException) { return null; }
        }
    }
}
