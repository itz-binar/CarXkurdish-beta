#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Itzbinar.BeamNGImporter.Editor
{
    public class BeamngImporterWindow : EditorWindow
    {
        string sourceRootAbsolute = string.Empty; // Root where vehicles/.., textures and dae live
        string materialsJsonPath = string.Empty;  // main.materials.json
        string torque3dCsFolder = string.Empty;   // folder containing *.cs material files
        string daeModelPath = string.Empty;       // .dae model file
        string pcConfigsFolder = string.Empty;    // folder containing *.pc

        string unityTargetFolderAbs = string.Empty; // absolute path under project for imported assets

        [MenuItem("Tools/Itzbinar/BeamNG Importer")]
        public static void Open()
        {
            GetWindow<BeamngImporterWindow>(true, "BeamNG Importer");
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Source (BeamNG files)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Select the root folder where your BeamNG vehicle files live. Then set specific file/folder paths.", MessageType.Info);

            using (new EditorGUILayout.VerticalScope("box"))
            {
                DrawPathField("Source Root", ref sourceRootAbsolute, true);
                DrawPathField("materials.json", ref materialsJsonPath, true);
                DrawPathField("Torque3D Materials (.cs) Folder", ref torque3dCsFolder, true);
                DrawPathField("Model (.dae)", ref daeModelPath, true);
                DrawPathField(".pc Configs Folder", ref pcConfigsFolder, true);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Unity Target", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                DrawPathField("Target Folder (Assets/...)", ref unityTargetFolderAbs, true, mustBeInsideAssets: true);
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Import Materials (JSON)"))
                {
                    ImportMaterialsJson();
                }
                if (GUILayout.Button("Import Materials (Torque3D .cs)"))
                {
                    ImportTorque3dMaterials();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Import Model + Assign Materials"))
                {
                    ImportModelAndAssignMaterials();
                }
                if (GUILayout.Button("Build Prefabs From .pc"))
                {
                    BuildPrefabsFromPc();
                }
            }
        }

        void DrawPathField(string label, ref string path, bool absolute, bool mustBeInsideAssets = false)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(220));
            EditorGUILayout.SelectableLabel(path, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (GUILayout.Button("...", GUILayout.Width(32)))
            {
                string picked = null;
                if (label.Contains("Folder")) picked = EditorUtility.OpenFolderPanel(label, string.IsNullOrEmpty(path) ? Application.dataPath : path, "");
                else picked = EditorUtility.OpenFilePanel(label, string.IsNullOrEmpty(path) ? Application.dataPath : Path.GetDirectoryName(path), "");

                if (!string.IsNullOrEmpty(picked))
                {
                    if (mustBeInsideAssets)
                    {
                        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                        if (!picked.StartsWith(project))
                        {
                            EditorUtility.DisplayDialog("Invalid Path", "Please pick a folder inside this project's Assets.", "OK");
                        }
                        else
                        {
                            path = picked;
                        }
                    }
                    else
                    {
                        path = picked;
                    }
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        Dictionary<string, Material> lastMaterialMap = new Dictionary<string, Material>(StringComparer.Ordinal);

        void ImportMaterialsJson()
        {
            if (string.IsNullOrEmpty(materialsJsonPath))
            {
                Debug.LogError("[BeamNG Importer] materials.json path is empty.");
                return;
            }
            EnsureTargetFolder();
            lastMaterialMap = BeamngMaterialConverter.ConvertMaterialsFromJson(materialsJsonPath, sourceRootAbsolute, unityTargetFolderAbs);
        }

        void ImportTorque3dMaterials()
        {
            if (string.IsNullOrEmpty(torque3dCsFolder) || !Directory.Exists(torque3dCsFolder))
            {
                Debug.LogError("[BeamNG Importer] Torque3D materials folder not set.");
                return;
            }
            EnsureTargetFolder();
            foreach (var cs in Directory.GetFiles(torque3dCsFolder, "*.cs", SearchOption.AllDirectories))
            {
                var dict = BeamngMaterialConverter.ConvertMaterialsFromTorque3dCs(cs, sourceRootAbsolute, unityTargetFolderAbs);
                foreach (var kv in dict) lastMaterialMap[kv.Key] = kv.Value;
            }
        }

        void ImportModelAndAssignMaterials()
        {
            if (string.IsNullOrEmpty(daeModelPath) || !File.Exists(daeModelPath))
            {
                Debug.LogError("[BeamNG Importer] DAE model path is invalid.");
                return;
            }

            // Copy DAE into project Assets under target folder
            EnsureTargetFolder();
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string modelTargetAbs = Path.Combine(unityTargetFolderAbs, Path.GetFileName(daeModelPath));
            if (!File.Exists(modelTargetAbs)) File.Copy(daeModelPath, modelTargetAbs);
            string assetPath = modelTargetAbs.Replace(project, string.Empty).Replace('\\', '/');
            if (!assetPath.StartsWith("/")) assetPath = "/" + assetPath;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (model == null)
            {
                Debug.LogError("[BeamNG Importer] Failed to import/load model.");
                return;
            }

            if (lastMaterialMap == null || lastMaterialMap.Count == 0)
            {
                Debug.LogWarning("[BeamNG Importer] No materials converted yet. Attempting assignment may do nothing.");
            }

            // Create prefab of the base model under target folder
            string prefabPath = Path.Combine(unityTargetFolderAbs, Path.GetFileNameWithoutExtension(daeModelPath) + "_Base.prefab");
            string prefabAssetPath = prefabPath.Replace(project, string.Empty).Replace('\\', '/');
            if (!prefabAssetPath.StartsWith("/")) prefabAssetPath = "/" + prefabAssetPath;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = Path.GetFileNameWithoutExtension(daeModelPath);
            DaeMaterialMapExtractor.AssignMaterialsByName(instance, lastMaterialMap);
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabAssetPath);
            DestroyImmediate(instance);

            if (prefab != null) Debug.Log($"[BeamNG Importer] Base model prefab created: {prefabAssetPath}");
        }

        void BuildPrefabsFromPc()
        {
            if (string.IsNullOrEmpty(pcConfigsFolder) || !Directory.Exists(pcConfigsFolder))
            {
                Debug.LogError("[BeamNG Importer] .pc configs folder invalid.");
                return;
            }

            // Find the base prefab created earlier
            string basePrefabName = Path.GetFileNameWithoutExtension(daeModelPath) + "_Base.prefab";
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string basePrefabAbs = Path.Combine(unityTargetFolderAbs, basePrefabName);
            string basePrefabAssetPath = basePrefabAbs.Replace(project, string.Empty).Replace('\\', '/');
            if (!basePrefabAssetPath.StartsWith("/")) basePrefabAssetPath = "/" + basePrefabAssetPath;
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(basePrefabAssetPath);
            if (basePrefab == null)
            {
                Debug.LogError("[BeamNG Importer] Base prefab not found. Import model first.");
                return;
            }

            foreach (var pc in Directory.GetFiles(pcConfigsFolder, "*.pc", SearchOption.AllDirectories))
            {
                var cfg = BeamngPcPrefabBuilder.LoadPcConfig(pc);
                BeamngPcPrefabBuilder.BuildPrefabVariantFromPc(basePrefab, cfg, unityTargetFolderAbs);
            }
        }

        void EnsureTargetFolder()
        {
            if (string.IsNullOrEmpty(unityTargetFolderAbs))
            {
                string defaultAbs = Path.Combine(Application.dataPath, "Itzbinar", "Imported");
                Directory.CreateDirectory(defaultAbs);
                unityTargetFolderAbs = defaultAbs;
            }
            else if (!Directory.Exists(unityTargetFolderAbs))
            {
                Directory.CreateDirectory(unityTargetFolderAbs);
            }
        }
    }
}
#endif