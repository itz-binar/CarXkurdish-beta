### Itzbinar BeamNG Importer (Unity URP)

- Import BeamNG vehicles (materials, model, .pc configs) into Unity URP.
- Converts BeamNG materials (main.materials.json and Torque3D .cs) to URP Lit materials, assigns to imported model, and builds prefabs from .pc files.

#### Install
- Copy the `Assets/Itzbinar/BeamNGImporter` folder into your Unity URP project.
- Ensure URP is installed and active. Shader used: `Universal Render Pipeline/Lit`.

#### Use
- Open: Tools → Itzbinar → BeamNG Importer.
- Set:
  - Source Root: folder that contains your BeamNG `vehicles/...` content and textures.
  - materials.json: the `main.materials.json` for the vehicle.
  - Torque3D Materials (.cs) Folder: optional folder with Torque3D `singleton Material(...)` files.
  - Model (.dae): the vehicle DAE file.
  - .pc Configs Folder: folder with BeamNG preset configs to build prefabs.
  - Target Folder (Assets/...): where imported assets and prefabs will be saved (inside Assets).
- Click buttons in order:
  1) Import Materials (JSON)
  2) Import Materials (Torque3D .cs) [optional]
  3) Import Model + Assign Materials
  4) Build Prefabs From .pc

#### Notes
- DDS textures: Unity may not import all DDS formats. The tool copies textures to `Assets/Itzbinar/ImportedTextures/` and logs warnings for DDS. Convert to PNG/TGA if needed.
- Clear Coat: If your URP version exposes `_ClearCoatMask` and `_ClearCoatSmoothness`, the values are assigned from BeamNG `clearCoatFactor` and `clearCoatRoughnessFactor` (converted to smoothness).
- Roughness: Unity smoothness = 1 − roughness.
- Material name mapping: the tool matches by material name. Ensure your created materials' names match the BeamNG `mapTo` or material `name`.
- .pc to prefab: The tool enables objects whose names equal selected part names. You may fine-tune variants manually if some parts do not map 1:1.
- JBEAM physics: Not included. You can parse JBEAM separately and add your own car controller integration.

#### Folder Structure
- Assets/Itzbinar/BeamNGImporter/Editor → importer scripts
- Assets/Itzbinar/BeamNGImporter/Runtime → data models and JSON
- Assets/Itzbinar/ImportedTextures → copied textures
- Your Target Folder → generated materials, model prefab, and prefab variants

#### License
- MiniJSON is MIT-licensed. Other code is provided as-is by Itzbinar.