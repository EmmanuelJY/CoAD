// Lo que hay en el equipo: versiones de AutoCAD, si está abierto y si falta WebView2.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;

namespace PanelSpotify.Setup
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

        public static bool HasWebView2()
        {
            const string client = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
            return HasVersion(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\" + client) ||
                   HasVersion(RegistryHive.LocalMachine, @"SOFTWARE\" + client) ||
                   HasVersion(RegistryHive.CurrentUser, @"Software\" + client);
        }

        private static bool HasVersion(RegistryHive hive, string path)
        {
            using (RegistryKey key = Open(hive, path))
                return key?.GetValue("pv") is string v && v.Length > 0 && v != "0.0.0.0";
        }

        private static RegistryKey Open(RegistryHive hive, string path)
        {
            try { return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64).OpenSubKey(path); }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException) { return null; }
        }
    }
}
