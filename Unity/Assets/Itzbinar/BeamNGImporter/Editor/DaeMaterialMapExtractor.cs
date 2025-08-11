#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

namespace Itzbinar.BeamNGImporter.Editor
{
    public static class DaeMaterialMapExtractor
    {
        public static void AssignMaterialsByName(GameObject modelRoot, Dictionary<string, Material> nameToMaterial)
        {
            if (modelRoot == null || nameToMaterial == null || nameToMaterial.Count == 0) return;

            var renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            int replaced = 0;
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string slotName = mats[i] != null ? mats[i].name : null;
                    // Unity may import materials as "<originalName> (Instance)" or similar
                    if (!string.IsNullOrEmpty(slotName))
                    {
                        string key = slotName;
                        if (key.EndsWith(" (Instance)", StringComparison.Ordinal)) key = key.Replace(" (Instance)", string.Empty);
                        if (nameToMaterial.TryGetValue(key, out var newMat))
                        {
                            mats[i] = newMat;
                            changed = true;
                            replaced++;
                        }
                    }
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                }
            }
            if (replaced > 0)
            {
                Debug.Log($"[BeamNG Importer] Assigned {replaced} material slots by name.");
            }
        }

        public static HashSet<string> ReadMaterialNamesFromDae(string daePath)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(daePath) || !File.Exists(daePath)) return set;
            try
            {
                var xdoc = XDocument.Load(daePath);
                XNamespace ns = xdoc.Root.Name.NamespaceName;
                var materials = xdoc.Descendants(ns + "material");
                foreach (var m in materials)
                {
                    var nameAttr = m.Attribute("name");
                    if (nameAttr != null) set.Add(nameAttr.Value);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BeamNG Importer] Failed to read DAE materials: {ex.Message}");
            }
            return set;
        }
    }
}
#endif