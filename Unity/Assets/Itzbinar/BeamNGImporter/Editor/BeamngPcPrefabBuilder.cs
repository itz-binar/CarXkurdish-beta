#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Itzbinar.BeamNGImporter.Editor
{
    public static class BeamngPcPrefabBuilder
    {
        public static PcConfig LoadPcConfig(string pcFile)
        {
            var cfg = new PcConfig { FilePath = pcFile };
            if (!File.Exists(pcFile)) return cfg;
            try
            {
                string json = File.ReadAllText(pcFile);
                var root = MiniJSON.Deserialize(json) as Dictionary<string, object>;
                if (root == null) return cfg;

                if (root.TryGetValue("mainPartName", out var m) && m is string main)
                {
                    cfg.MainPartName = main;
                }

                if (root.TryGetValue("parts", out var p) && p is Dictionary<string, object> parts)
                {
                    foreach (var kv in parts)
                    {
                        var val = kv.Value as string;
                        if (!string.IsNullOrEmpty(val)) cfg.Parts[kv.Key] = val;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BeamNG Importer] Failed to load pc config {pcFile}: {ex.Message}");
            }
            return cfg;
        }

        public static GameObject BuildPrefabVariantFromPc(GameObject baseModel, PcConfig cfg, string targetFolder)
        {
            if (baseModel == null || cfg == null) return null;
            string prefabName = Path.GetFileNameWithoutExtension(cfg.FilePath);
            string assetPath = GetPrefabAssetPath(targetFolder, prefabName + ".prefab");

            // Instantiate temporary working copy
            var instance = UnityEngine.Object.Instantiate(baseModel);
            instance.name = prefabName;

            // Apply part selections by enabling objects matching selected names
            int matched = 0;
            foreach (var kv in cfg.Parts)
            {
                string selection = kv.Value;
                if (string.IsNullOrEmpty(selection)) continue;
                var go = FindChildRecursive(instance.transform, selection);
                if (go != null)
                {
                    go.gameObject.SetActive(true);
                    matched++;
                }
            }

            // Save prefab
            EnsureFolder(targetFolder);
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, assetPath);
            UnityEngine.Object.DestroyImmediate(instance);
            if (prefab != null)
            {
                Debug.Log($"[BeamNG Importer] Prefab created: {assetPath} (matched {matched} parts)");
            }
            return prefab;
        }

        static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name.Equals(name, StringComparison.Ordinal)) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                var r = FindChildRecursive(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static string GetPrefabAssetPath(string targetFolder, string fileName)
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string abs = Path.Combine(targetFolder, fileName);
            string rel = abs.Replace(project, string.Empty).Replace('\\', '/');
            if (!rel.StartsWith("/")) rel = "/" + rel;
            return rel;
        }

        static void EnsureFolder(string absolutePath)
        {
            if (!Directory.Exists(absolutePath)) Directory.CreateDirectory(absolutePath);
        }
    }
}
#endif