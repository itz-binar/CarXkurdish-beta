#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Itzbinar.BeamNGImporter.Editor
{
    public static class BeamngMaterialConverter
    {
        public static Dictionary<string, Material> ConvertMaterialsFromJson(string materialsJsonPath, string sourceRootAbsolute, string unityTargetFolder)
        {
            var created = new Dictionary<string, Material>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(materialsJsonPath) || !File.Exists(materialsJsonPath))
            {
                Debug.LogWarning($"[BeamNG Importer] materials json not found: {materialsJsonPath}");
                return created;
            }

            string json = File.ReadAllText(materialsJsonPath);
            var rootObj = MiniJSON.Deserialize(json) as Dictionary<string, object>;
            if (rootObj == null)
            {
                Debug.LogWarning("[BeamNG Importer] Failed to parse materials JSON");
                return created;
            }

            EnsureFolder(unityTargetFolder);
            string materialsFolder = Path.Combine(unityTargetFolder, "Materials");
            EnsureFolder(materialsFolder);

            foreach (var kv in rootObj)
            {
                var matKey = kv.Key;
                var matDict = kv.Value as Dictionary<string, object>;
                if (matDict == null) continue;

                var info = ExtractMaterialInfoFromJson(matKey, matDict);
                var unityMat = CreateOrUpdateUnityMaterial(info, sourceRootAbsolute, materialsFolder);
                if (unityMat != null)
                {
                    created[info.Name ?? matKey] = unityMat;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return created;
        }

        public static Dictionary<string, Material> ConvertMaterialsFromTorque3dCs(string csFilePath, string sourceRootAbsolute, string unityTargetFolder)
        {
            var created = new Dictionary<string, Material>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(csFilePath) || !File.Exists(csFilePath))
            {
                Debug.LogWarning($"[BeamNG Importer] T3D material file not found: {csFilePath}");
                return created;
            }

            EnsureFolder(unityTargetFolder);
            string materialsFolder = Path.Combine(unityTargetFolder, "Materials");
            EnsureFolder(materialsFolder);

            string text = File.ReadAllText(csFilePath);

            foreach (Match block in Regex.Matches(text, @"singleton\s+Material\(([^\)]+)\)\s*\{([\s\S]*?)\};", RegexOptions.Multiline))
            {
                string name = block.Groups[1].Value.Trim();
                string body = block.Groups[2].Value;
                var info = ExtractMaterialInfoFromTorque3dBody(name, body);
                var unityMat = CreateOrUpdateUnityMaterial(info, sourceRootAbsolute, materialsFolder);
                if (unityMat != null)
                {
                    created[info.MapTo ?? info.Name ?? name] = unityMat;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return created;
        }

        static BeamngMaterialInfo ExtractMaterialInfoFromJson(string key, Dictionary<string, object> matDict)
        {
            var info = new BeamngMaterialInfo();
            info.Name = GetString(matDict, "name") ?? key;
            info.MapTo = GetString(matDict, "mapTo") ?? info.Name;
            info.ClassName = GetString(matDict, "class");
            info.DoubleSided = GetBool(matDict, "doubleSided");
            info.DynamicCubemap = GetBool(matDict, "dynamicCubemap");

            var stages = GetList(matDict, "Stages");
            if (stages != null && stages.Count > 0)
            {
                var s0 = stages[0] as Dictionary<string, object>;
                if (s0 != null)
                {
                    info.BaseColorMap = GetString(s0, "baseColorMap");
                    info.MetallicFactor = GetFloat(s0, "metallicFactor");
                    info.RoughnessFactor = GetFloat(s0, "roughnessFactor");
                    info.ClearCoatFactor = GetFloat(s0, "clearCoatFactor");
                    info.ClearCoatRoughnessFactor = GetFloat(s0, "clearCoatRoughnessFactor");
                    info.EmissiveMap = GetString(s0, "emissiveMap");
                    info.BaseColorFactor = ToColor(GetList(s0, "baseColorFactor"));
                    info.EmissiveFactor = ToColor3(GetList(s0, "emissiveFactor"));
                }
            }

            // Fallbacks on material root
            if (info.BaseColorFactor == null)
            {
                info.BaseColorFactor = ToColor(GetList(matDict, "baseColorFactor"));
            }

            return info;
        }

        static BeamngMaterialInfo ExtractMaterialInfoFromTorque3dBody(string name, string body)
        {
            var info = new BeamngMaterialInfo();
            info.Name = name;
            info.MapTo = MatchValue(body, @"\bmapTo\s*=\s*\"([^\"]+)\"\s*;");
            info.BaseColorMap = MatchValue(body, @"\bbaseColorMap\[0\]\s*=\s*\"([^\"]+)\"\s*;")
                               ?? MatchValue(body, @"\bdiffuseMap\[0\]\s*=\s*\"([^\"]+)\"\s*;");
            info.NormalMap = MatchValue(body, @"\bnormalMap\[0\]\s*=\s*\"([^\"]+)\"\s*;");
            info.EmissiveMap = MatchValue(body, @"\bemissiveMap\[0\]\s*=\s*\"([^\"]+)\"\s*;");

            info.MetallicFactor = MatchFloat(body, @"\bmetallicFactor\[0\]\s*=\s*\"?([0-9eE\.+-]+)\"?\s*;");
            info.RoughnessFactor = MatchFloat(body, @"\broughnessFactor\[0\]\s*=\s*\"?([0-9eE\.+-]+)\"?\s*;");
            info.ClearCoatFactor = MatchFloat(body, @"\bclearCoatFactor\[0\]\s*=\s*\"?([0-9eE\.+-]+)\"?\s*;");
            info.ClearCoatRoughnessFactor = MatchFloat(body, @"\bclearCoatRoughnessFactor\[0\]\s*=\s*\"?([0-9eE\.+-]+)\"?\s*;");

            var baseColor = MatchValue(body, @"\bbaseColorFactor\[0\]\s*=\s*\"([^\"]+)\"\s*;");
            if (!string.IsNullOrEmpty(baseColor))
            {
                info.BaseColorFactor = ParseColor4(baseColor);
            }

            var emissive = MatchValue(body, @"\bemissiveFactor\[0\]\s*=\s*\"([^\"]+)\"\s*;");
            if (!string.IsNullOrEmpty(emissive))
            {
                info.EmissiveFactor = ParseColor3(emissive);
            }

            // Double sided
            var doubleSided = MatchValue(body, @"\bdoubleSided\s*=\s*\"?([01])\"?\s*;");
            if (doubleSided == "1") info.DoubleSided = true; else if (doubleSided == "0") info.DoubleSided = false;

            return info;
        }

        static string MatchValue(string text, string pattern)
        {
            var m = Regex.Match(text, pattern, RegexOptions.Multiline);
            if (m.Success && m.Groups.Count > 1) return m.Groups[1].Value.Trim();
            return null;
        }

        static float? MatchFloat(string text, string pattern)
        {
            var s = MatchValue(text, pattern);
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return f;
            return null;
        }

        static string GetString(Dictionary<string, object> dict, string key)
        {
            if (dict.TryGetValue(key, out var v))
            {
                return v as string;
            }
            return null;
        }

        static bool? GetBool(Dictionary<string, object> dict, string key)
        {
            if (dict.TryGetValue(key, out var v))
            {
                if (v is bool b) return b;
                if (v is string s)
                {
                    if (s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
                    if (s == "0" || s.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
                }
            }
            return null;
        }

        static float? GetFloat(Dictionary<string, object> dict, string key)
        {
            if (dict.TryGetValue(key, out var v))
            {
                if (v is double d) return (float)d;
                if (v is float f) return f;
                if (v is int i) return i;
                if (v is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var fs)) return fs;
            }
            return null;
        }

        static List<object> GetList(Dictionary<string, object> dict, string key)
        {
            if (dict.TryGetValue(key, out var v))
            {
                return v as List<object>;
            }
            return null;
        }

        static Color? ToColor(List<object> list)
        {
            if (list == null || list.Count < 3) return null;
            float r = ToFloat(list[0]);
            float g = ToFloat(list[1]);
            float b = ToFloat(list[2]);
            float a = list.Count > 3 ? ToFloat(list[3]) : 1f;
            return new Color(r, g, b, a);
        }

        static Color? ToColor3(List<object> list)
        {
            if (list == null || list.Count < 3) return null;
            float r = ToFloat(list[0]);
            float g = ToFloat(list[1]);
            float b = ToFloat(list[2]);
            return new Color(r, g, b, 1f);
        }

        static float ToFloat(object o)
        {
            if (o is double d) return (float)d;
            if (o is float f) return f;
            if (o is int i) return i;
            if (o is long l) return l;
            if (o is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var fs)) return fs;
            return 0f;
        }

        static Color ParseColor4(string s)
        {
            // expected: "r g b a"
            var parts = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            float r = parts.Length > 0 ? float.Parse(parts[0], CultureInfo.InvariantCulture) : 1f;
            float g = parts.Length > 1 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : 1f;
            float b = parts.Length > 2 ? float.Parse(parts[2], CultureInfo.InvariantCulture) : 1f;
            float a = parts.Length > 3 ? float.Parse(parts[3], CultureInfo.InvariantCulture) : 1f;
            return new Color(r, g, b, a);
        }

        static Color ParseColor3(string s)
        {
            var parts = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            float r = parts.Length > 0 ? float.Parse(parts[0], CultureInfo.InvariantCulture) : 1f;
            float g = parts.Length > 1 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : 1f;
            float b = parts.Length > 2 ? float.Parse(parts[2], CultureInfo.InvariantCulture) : 1f;
            return new Color(r, g, b, 1f);
        }

        static void EnsureFolder(string absolutePath)
        {
            if (!Directory.Exists(absolutePath))
            {
                Directory.CreateDirectory(absolutePath);
            }
        }

        static Material CreateOrUpdateUnityMaterial(BeamngMaterialInfo info, string sourceRootAbsolute, string materialsFolder)
        {
            string shaderName = "Universal Render Pipeline/Lit";
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[BeamNG Importer] URP Lit shader not found: {shaderName}. Make sure URP is installed.");
                return null;
            }

            string safeName = SanitizeFileName(info.MapTo ?? info.Name ?? "BeamNG_Material");
            string relAssetPath = CombineToAssetPath(materialsFolder, safeName + ".mat");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(relAssetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, relAssetPath);
            }

            // Base color and albedo map
            if (info.BaseColorFactor.HasValue)
            {
                SetColorIf(mat, "_BaseColor", info.BaseColorFactor.Value);
            }
            if (!string.IsNullOrEmpty(info.BaseColorMap))
            {
                var tex = ImportTextureIfNeeded(info.BaseColorMap, sourceRootAbsolute);
                if (tex != null)
                {
                    SetTextureIf(mat, "_BaseMap", tex);
                }
            }

            // Metallic and smoothness (Unity smoothness = 1 - roughness)
            if (info.MetallicFactor.HasValue)
            {
                SetFloatIf(mat, "_Metallic", Mathf.Clamp01(info.MetallicFactor.Value));
            }
            if (info.RoughnessFactor.HasValue)
            {
                float smooth = 1f - Mathf.Clamp01(info.RoughnessFactor.Value);
                SetFloatIf(mat, "_Smoothness", smooth);
            }

            // Emission
            if (info.EmissiveFactor.HasValue)
            {
                Color ec = info.EmissiveFactor.Value;
                SetColorIf(mat, "_EmissionColor", ec);
                mat.EnableKeyword("_EMISSION");
            }
            if (!string.IsNullOrEmpty(info.EmissiveMap))
            {
                var et = ImportTextureIfNeeded(info.EmissiveMap, sourceRootAbsolute, true);
                if (et != null)
                {
                    SetTextureIf(mat, "_EmissionMap", et);
                    mat.EnableKeyword("_EMISSION");
                }
            }

            // Normal map
            if (!string.IsNullOrEmpty(info.NormalMap))
            {
                var nt = ImportTextureIfNeeded(info.NormalMap, sourceRootAbsolute, true);
                if (nt != null)
                {
                    SetTextureIf(mat, "_BumpMap", nt);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            // Clear coat (if supported in this URP version)
            if (info.ClearCoatFactor.HasValue && mat.HasProperty("_ClearCoatMask"))
            {
                SetFloatIf(mat, "_ClearCoatMask", Mathf.Clamp01(info.ClearCoatFactor.Value));
            }
            if (info.ClearCoatRoughnessFactor.HasValue && mat.HasProperty("_ClearCoatSmoothness"))
            {
                float ccSmooth = 1f - Mathf.Clamp01(info.ClearCoatRoughnessFactor.Value);
                SetFloatIf(mat, "_ClearCoatSmoothness", ccSmooth);
            }

            // Double sided
            if (info.DoubleSided.HasValue && mat.HasProperty("_Cull"))
            {
                // 2 = Back, 0 = Off
                mat.SetFloat("_Cull", info.DoubleSided.Value ? 0f : 2f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name;
        }

        static string CombineToAssetPath(string absoluteFolder, string fileName)
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string abs = Path.Combine(absoluteFolder, fileName);
            string rel = abs.Replace(project, string.Empty).Replace('\\', '/');
            if (!rel.StartsWith("/")) rel = "/" + rel;
            return rel;
        }

        static void SetFloatIf(Material mat, string prop, float value)
        {
            if (mat.HasProperty(prop)) mat.SetFloat(prop, value);
        }
        static void SetColorIf(Material mat, string prop, Color value)
        {
            if (mat.HasProperty(prop)) mat.SetColor(prop, value);
        }
        static void SetTextureIf(Material mat, string prop, Texture tex)
        {
            if (mat.HasProperty(prop)) mat.SetTexture(prop, tex);
        }

        static Texture2D ImportTextureIfNeeded(string sourcePath, string sourceRootAbsolute, bool sRGB = true)
        {
            if (string.IsNullOrEmpty(sourcePath)) return null;
            string normalized = sourcePath.Replace('\\', '/');

            // Handle paths starting with /vehicles/... relative to source root
            if (normalized.StartsWith("/"))
            {
                normalized = normalized.TrimStart('/');
            }

            string absPath;
            if (Path.IsPathRooted(sourcePath))
            {
                absPath = sourcePath;
            }
            else
            {
                absPath = Path.Combine(sourceRootAbsolute, normalized);
            }

            if (!File.Exists(absPath))
            {
                // Try also without leading vehicles/
                var alt = Path.Combine(sourceRootAbsolute, "vehicles", normalized);
                if (File.Exists(alt)) absPath = alt; else
                {
                    Debug.LogWarning($"[BeamNG Importer] Texture not found: {sourcePath} -> {absPath}");
                    return null;
                }
            }

            string ext = Path.GetExtension(absPath).ToLowerInvariant();
            if (ext == ".dds")
            {
                Debug.LogWarning($"[BeamNG Importer] DDS texture referenced. Unity might not import all DDS variants. Consider converting to PNG: {absPath}");
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string texturesFolder = Path.Combine(projectRoot, "Assets", "Itzbinar", "ImportedTextures");
            if (!Directory.Exists(texturesFolder)) Directory.CreateDirectory(texturesFolder);

            string targetAbs = Path.Combine(texturesFolder, Path.GetFileName(absPath));
            try
            {
                if (!File.Exists(targetAbs)) File.Copy(absPath, targetAbs);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BeamNG Importer] Failed to copy texture: {absPath} -> {targetAbs}. {ex.Message}");
            }

            string assetPath = targetAbs.Replace(projectRoot, string.Empty).Replace('\\', '/');
            if (!assetPath.StartsWith("/")) assetPath = "/" + assetPath;

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = sRGB;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
#endif