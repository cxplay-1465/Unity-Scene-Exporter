# Unity Scene Exporter 1.4.0

- Index game-wide resources, search by name or file, save textures and audio separately.
- Restore hidden branches, append levels with shared texture previews, improve depth handling for opaque atlases.
- Resize and filter tiles, navigate mesh instances, save camera and object bookmarks.
- Switch between Russian and English, search with optional Russian name hints, detach sidebar and inspector.

# Unity Scene Exporter 1.3.0

- **1.3.0** — Home, Scene, Assets, Export and Settings workspaces, textured mesh tiles, favorites, batch export and format selection. Static batches reuse matching local geometry with identical indices and UVs within 0.0001 units. Scene instances retain their own materials and transforms. The gallery shows the first instance.
- **1.2.0** — Scene light preview, exposure, light export, persistent preferences and optional backface culling.
- **1.1.0** — OpenGL optimizations, additive scenes, isolation and shared skeleton export for supported rigs.

# Unity Scene Exporter 1.0.3

First public release for Windows x64. Extract the ZIP into a writable folder and run UnitySceneExporter.exe with .NET 10 Desktop Runtime installed. Blender is required for FBX and BLEND export.

## Version history

- **1.0.3** — GPL-3.0-only release, portable startup, bilingual documentation and a Windows CI template in docs/build.yml.
- **1.0.2** — Unity 6000.4 support, static batch extraction, external vertex streams and Unity 6 audio references.
- **1.0.1** — Fly and orbit controls, resizable Inspector, transparency sorting and baked poses for supported skinned meshes.
- **1.0.0** — Unity 2022.3 scene browsing, hierarchy, material inspection, audio preview and mesh or subtree export.

Skinned meshes are exported as static geometry. Original game shaders, editable rigs and animation are outside this release.
