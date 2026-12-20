# Unity Scene Exporter

A Windows desktop viewer for Unity game builds. Open a local `*_Data` folder, browse a scene, and export a mesh or hierarchy to FBX and Blender. The viewer reads serialized files directly and runs independently of the Unity Editor. The interface supports English and Russian. Switch languages in Settings (Ctrl+,).

[Русская инструкция](#русская-инструкция) · [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.txt)

## 1.5.0 preview 2 · Final preview

Lit and Scene support common Unity normal, metallic, smoothness, roughness, emission and ambient occlusion maps. Toggle Material maps below the viewport. Scene can also display baked color lightmaps using the renderer index, UV2 (fallback UV0) and per-instance atlas transform. The baked lighting option is disabled when no usable map is found. Custom shaders are approximated. No directional lightmaps, shadow masks or screen-space AO. Material previews use additional RAM and GPU memory. The toggles affect rendering, not asset loading or FBX / BLEND export.

В Lit и Scene доступны карты материалов. Для сравнения включите и выключите их под окном просмотра. В Scene отдельно включается запечённый свет, если у уровня есть подходящая карта. Для проверки используйте PAPERHEAD level6, BatIM level6 и BATDR Old Studio (динамическое освещение). Поддержаны цветовые карты освещения и AO из текстур. Направленные карты, маски теней и экранное затенение не реализованы. Отображение игровых шейдеров приближённое. Переключатели не выгружают карты из памяти и не влияют на экспорт.

## 1.5.0 preview 1 · Rendering

Choose Unlit, Lit, Scene, Wireframe, MatCap or Normals in the viewport. Normals displays world-space face normals. Settings controls MSAA, anisotropic filtering and preview fog for Lit and Scene. GPU limits apply. Use the axis labels below the view to align or reverse the camera. PNG renders the viewport at the selected width with its original aspect ratio, without UI or selection tint.

В списке над сценой появились Wireframe, MatCap и Normals (нормали граней в мировых координатах). В настройках доступны MSAA, анизотропная фильтрация и туман для Lit и Scene. Клик по оси под окном просмотра выравнивает камеру, повторный клик меняет сторону. PNG сохраняет кадр без интерфейса и подсветки выделения.

## 1.4.1 preview 1 · Unreal Engine

Choose **Export → Unreal Engine 4 / 5** before adding jobs. FBX only, via Blender. Output goes to `<root>/<game>_Data/Unreal/Meshes` with relative texture folders. Import at scale 1 with default axes. Unity +Z becomes Unreal +X, +X becomes +Y, and +Y becomes +Z. One Unity unit becomes 100 cm. The root is centered. Mesh-only export uses local coordinates. Branch export retains child transforms. Rig uses the scene pose.

For static meshes, Lightmap UV creates a second channel when missing. UCX generates a single convex hull per solid mesh, which can fill openings. This is not a copy of the game's colliders. In UE 5.6 use the legacy FBX importer for UCX. The default Interchange import missed the test hull. Some skeletal imports trigger automatic bind pose reconstruction. Check deformation before using them in production. Base textures only. No animation export yet.

**Экспорт → Unreal Engine 4 / 5** выбирается до добавления в очередь. Требуется Blender. Импортируйте FBX с масштабом 1 и стандартными осями. Для рига включите «Риг · поза сцены». Для статических моделей Lightmap UV создаёт недостающий второй канал. UCX строит одну выпуклую оболочку, поэтому проёмы могут закрыться. В UE 5.6 для UCX используйте классический FBX Importer. Interchange пропустил тестовую коллизию. При автоматическом восстановлении позы привязки проверьте деформацию скелета. Экспортируются базовые текстуры, без анимаций.

## 1.4.0 preview 6

Use ↗ in Hierarchy, Assets or Inspector to open the panel in a separate window. Close it or press ↙ to dock it again. Window positions are remembered during the session.

Кнопка ↗ отделяет боковую панель Hierarchy / Assets или Inspector. Закройте окно или нажмите ↙, чтобы вернуть панель. Положение окна запоминается до выхода из программы.

## 1.4.0 preview 5

Settings → Interface language switches between Russian and English. Optional Russian name hints support searching the hierarchy, Assets and Global. Names on disk, in exports and on the clipboard are unchanged.

В настройках (Ctrl+,) можно выбрать язык и отдельно включить русские подсказки. В файле `names.ru.txt` рядом с программой можно добавить слово или пару слов в формате `door frame=дверная коробка`. Используйте UTF-8. После правок перезапустите программу. Для `SM_DoorFrame_01` работают запросы «дверь», «дверная коробка» и исходное имя.

## 1.3.0 night 2

Assets shows a tile gallery with on-demand mesh thumbnails. Double-click a tile or press Enter to inspect it. Esc returns to the gallery. Use Ctrl or Shift to select multiple meshes.

В Assets появилась галерея с миниатюрами мешей. Двойной щелчок или Enter открывает крупный просмотр, Esc возвращает к плиткам. Ctrl и Shift позволяют выбрать несколько мешей.

## 1.3.0 night 1

Home remembers recent games and levels. Scene and Assets share the loaded scene. Use Ctrl+F to search, Tab to hide panels, F11 for fullscreen and Ctrl+, for settings. Select meshes with Ctrl or Shift in Assets to queue multiple exports. The Export page snapshots format, rig, texture, lighting and output settings when adding jobs. Ctrl+E exports the selected mesh immediately, Ctrl+Shift+E exports its branch. Jobs are held in memory until the app closes. Recent paths, favorites and window sizes are stored locally in `%LOCALAPPDATA%\UnitySceneExporter\library.json`.

**Управление.** Home открывает недавние игры на последнем уровне. Scene и Assets используют общую сцену. Ctrl+F открывает поиск, Tab скрывает панели, F11 включает полный экран. В Assets выделите меши через Ctrl или Shift и добавьте их в очередь. Формат, риг, текстуры, освещение и папка фиксируются при добавлении. Ctrl+E сразу экспортирует меш, Ctrl+Shift+E — ветку. Очередь хранится до закрытия приложения.

## 1.2.0 night 2

Open **⚙** or press **Ctrl+,** to change the theme, horizontal field of view, backface culling, export root and Blender executable. Settings are stored in `%LOCALAPPDATA%\UnitySceneExporter\settings.json`. Backface culling applies to rendering and picking. Leave it off for two-sided surfaces.

**Настройки** открываются кнопкой ⚙ или сочетанием Ctrl+запятая. Выберите тему, угол обзора, отсечение обратных граней, путь к Blender и папку экспорта. Пустые пути возвращают стандартное расположение экспорта и автоматический поиск Blender. После сброса нажмите «Сохранить».

## 1.2.0 night 1

Cycle **Unlit → Lit → Scene** to preview lights from the loaded scenes. In Scene mode the exposure slider adjusts brightness in EV. The Lights catalog shows source parameters in Inspector. Each draw uses up to eight nearby lights. Area lights are approximated as points. No baked lightmaps, shadow maps or game post-processing are applied. Branch exports include Blender lights with approximate power conversion.

В режиме **Scene** используются источники света из сцен. Ползунок меняет экспозицию, а в списке **Lights** можно выбрать источник и посмотреть его параметры. Тени и запечённое освещение пока не воспроизводятся.

## 1.1.0 preview 3

Requires OpenGL 3.3 and a current graphics driver. Mesh data and textures are kept on the GPU. Use **Добавлять** to load additional levels in world coordinates. The left dropdown lists meshes, materials, textures and audio referenced by loaded scenes. Selecting an asset opens its first owner. In the viewport use H to hide a branch, / to isolate and Alt+H to restore visibility. These controls affect the preview only.

**Риг · поза сцены** exports one editable armature per shared skeleton using the scene pose as its rest pose. Bone orientations and lengths are reconstructed. Unsupported meshes fall back to static export.

## Quick start

1. Install the **.NET 10 Desktop Runtime** for Windows x64. For exports, install Blender (tested with 5.3.1). [Download .NET](https://dotnet.microsoft.com/download/dotnet/10.0) · [Download Blender](https://www.blender.org/download/)
2. Extract the entire release ZIP to a writable folder and run `UnitySceneExporter.exe`. Keep the DLLs and `export.py` beside it.
3. Click **Открыть _Data** and select a folder containing `level0`, `level1` and related assets. Select a level in the top bar. Some startup scenes contain no geometry.
4. Select an object in the viewport or **Scene Hierarchy**. Press **F** to frame it. **Inspector** shows the source mesh, asset file, material slots, texture settings and audio clips.
5. Choose **Экспорт меша** for one mesh or **Экспорт ветки** for the selected subtree. Select `blender.exe` if prompted. Blender runs in the background.

Output goes to `Exported/<Game_Data>/Meshes/` beside the executable. The selected branch root moves to the origin and retains its local rotation and scale. Child transforms remain relative to their parents. The BLEND file uses Plain Axes empties and packed base textures. Keep the texture directory with the FBX. Duplicate names receive numeric suffixes.

| Control | Action |
| --- | --- |
| Left click / double-click | Select / frame |
| Right drag / middle drag | Look around / pan |
| Полёт / Орбита | Switch fly and orbit modes |
| WASD, Q / E, Shift | Fly, descend / ascend, accelerate |
| Wheel | Fly speed or orbit distance |
| Unlit / Lit | Toggle uniform or directional lighting |

## Compatibility

Targets unpacked Windows player data from Unity 2022.3 and 6000.4. Tested with builds using 2022.3.62f2 and 6000.4.1f1. Other layouts, bundles and runtime-generated content are outside the current loader's scope.

The preview approximates shaders using base textures and mip levels. Export uses full-resolution base textures and UV0. Supported texture formats include Alpha8, RGBA32, BGRA32, DXT1, DXT5 and BC7. By default skinned meshes export as static geometry with the scene pose baked where supported. Animation clips, blend shapes, Terrain and game logic are outside this release. Audio playback depends on Windows codecs.

## Build from source

On Windows with the .NET 10 SDK, run the following from the repository root.

```powershell
dotnet restore Desktop --locked-mode
dotnet publish Desktop -c Release --no-restore -p:DebugType=None -o dist
.\dist\UnitySceneExporter.exe 'D:\Games\Example\Example_Data'
```

For a scene summary without opening the window, run `dotnet dist/UnitySceneExporter.dll --scan "D:\Games\Example\Example_Data\level1"`.

For bug reports, include the viewer version, Unity build version, level number, steps to reproduce and the status message. Please omit game files and personal paths.

## Русская инструкция

Для запуска нужен **.NET Desktop Runtime 10 x64**. Распакуйте весь архив в папку с правом записи и запустите `UnitySceneExporter.exe`. Для экспорта потребуется Blender.

- Нажмите **Открыть _Data** и выберите папку с файлами `levelN`. Переключайте сцены в верхней панели. В стартовой сцене может не быть моделей.
- Выберите объект мышью или через **Scene Hierarchy**. Клавиша **F** приближает камеру. Для поиска источников звука введите `AudioSource`.
- ПКМ управляет обзором, СКМ сдвигает камеру. В полёте используйте WASD, Q/E для высоты и Shift для ускорения. Колесо меняет скорость полёта или расстояние на орбите.
- В **Inspector** можно посмотреть материалы, текстуры и параметры. Потяните за левый край панели, чтобы изменить ширину.
- **Экспорт меша** сохраняет одну модель. **Экспорт ветки** помещает корень в начало координат и сохраняет локальные трансформации потомков. Результат появится в `Exported/<Game_Data>/Meshes/` рядом с программой. Включите «Риг · поза сцены» для экспорта общей арматуры для мешей одного скелета. Исходной позой служит поза сцены.
- Нужна поддержка OpenGL 3.3. Флажок «Добавлять» позволяет совместить уровни. В списке слева доступны ресурсы загруженных сцен. В окне просмотра H скрывает ветку, / изолирует, Alt+H возвращает видимость.

## License

GNU GPL version 3 only (`GPL-3.0-only`). See [LICENSE](LICENSE). Third-party libraries retain their own licenses. The distribution contains no game assets.
