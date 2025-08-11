using System.Collections.Generic;
using UnityEngine;

namespace Itzbinar.BeamNGImporter
{
    public sealed class BeamngVehicleContext
    {
        public string VehicleName;
        public string SourceRootAbsolute;
        public string UnityTargetFolder;

        public string MaterialsJsonPath; // main.materials.json
        public List<string> Torque3dMaterialCsFiles = new List<string>();
        public string DaeModelPath;
        public string PcConfigsFolder; // folder containing *.pc
    }

    public sealed class BeamngMaterialInfo
    {
        public string Name;
        public string MapTo;
        public string ClassName;

        public string BaseColorMap;
        public Color? BaseColorFactor;
        public float? MetallicFactor;
        public float? RoughnessFactor;
        public float? ClearCoatFactor;
        public float? ClearCoatRoughnessFactor;

        public string NormalMap;
        public string EmissiveMap;
        public Color? EmissiveFactor;

        public bool? DoubleSided;
        public bool? DynamicCubemap;
    }

    public sealed class PcConfig
    {
        public string FilePath;
        public string MainPartName;
        public Dictionary<string, string> Parts = new Dictionary<string, string>();
    }
}