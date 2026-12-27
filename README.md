# Unity Scene Exporter

A Windows desktop viewer for Unity game builds. Open a local `*_Data` folder, browse a scene, and export a mesh or hierarchy to FBX and Blender. The viewer reads serialized files directly and runs independently of the Unity Editor. The interface supports English and Russian. Switch languages in Settings (Ctrl+,).

[Русская инструкция](#русская-инструкция) · [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.txt)

[Download for Windows x64](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/latest) · [Release notes / История изменений](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases)

## Quick start

1. Install the **.NET 10 Desktop Runtime** for Windows x64. For exports, install Blender (tested with 5.3.1). [Download .NET](https://dotnet.microsoft.com/download/dotnet/10.0) · [Download Blender](https://www.blender.org/download/)
2. Extract the entire release ZIP to a writable folder and run `UnitySceneExporter.exe`. Keep the DLLs and `export.py` beside it.
3. Click **Open game** and select a folder containing `level0`, `level1` and related assets. Select a level in the top bar. Some startup scenes contain no geometry.
4. Select an object in the viewport or **Outliner**. Press **F** to frame it. **Details** shows the source mesh, asset file, material slots, texture settings and audio clips.
5. Choose **Экспорт меша** for one mesh or **Экспорт ветки** for the selected subtree. Select `blender.exe` if prompted. Blender runs in the background.

Output goes to `Exported/<Game_Data>/Meshes/` beside the executable. The selected branch root moves to the origin and retains its local rotation and scale. Child transforms remain relative to their parents. The BLEND file uses Plain Axes empties and packed base textures. All new PNGs share one directory, `<export root>/Exports/`. Keep its relative location when moving FBX files. Identical PNGs are reused across games. Duplicate names receive numeric suffixes.

| Control | Action |
| --- | --- |
| Left click / double-click | Select / frame |
| Right drag / middle drag | Look around / pan |
| Полёт / Орбита | Switch fly and orbit modes |
| WASD, Q / E, Shift | Fly, descend / ascend, accelerate |
| Wheel | Fly speed or orbit distance |
| Unlit / Lit / Scene | Base color / directional light / scene lights with exposure |
| H · `/` · Alt+H | Hide branch / isolate / restore visibility |
| Ctrl+Space | Toggle the Content Drawer in Scene. Double-click an asset to frame its object. |
| Ctrl+F / Tab / F11 | Search / hide panels / fullscreen |
| Ctrl+E / Ctrl+Shift+E | Export mesh / export branch |
| Ctrl+, | Settings, export folder and Blender path |

**Scene assets** lists resources in the loaded scenes. Double-click a tile to inspect it and press Esc to return. Use Ctrl or Shift to queue several meshes. **Game library** searches game files and can save textures and audio directly.

For large maps, set scene texture previews to 512 or 256 px in Settings. Reload a level with additive loading off to start a new cache, then add other levels. The default is 1024 px. The loader uses available mip levels, so some images can be larger. PNG and model exports use the original textures. Select a level root in the Outliner to see estimated GPU texture storage across all loaded levels, or click **Unload level**. Queued exports can keep source data in memory.

Enable **Rig** for an editable armature per shared skeleton. Choose Bind Pose or use the scene pose as rest. Unsupported meshes fall back to static export.

### Characters outside scenes

Open Game library → Browse game without a scene. Choose Prefab or SkinnedMesh and open the result in 3D. This replaces the viewport with a hierarchy from a serialized asset file. Prefab entries are inferred from root transforms. Avatar and AnimatorController entries show metadata only.

Select a character in Scene, return to Game library and enable Find clips for the selected character. Select individual clips before queueing an export or clear the selection to restore automatic controller matching. Selection persists until cleared or another folder opens. Compatibility is estimated from bone paths and checked again during export.

### Animation preview

Select a rigged mesh or character root in Scene. In Game library enable **Find clips for the selected character**, select a compatible Generic clip and click **Play in Scene**. Use the timeline to scrub, step by frame, change speed or show the skeleton. Closing playback restores the scene. The preview affects compatible meshes under the selection only. The rotation mode is saved per selected clip when adding a rig to the queue.

### Character export

Enable **Export rig** and **Bind Pose** to use the inverse Unity bind matrices as the skeleton rest pose. Disable Bind Pose to keep the current scene pose as rest. The original bind pose may be crouched. Blend Shapes become relative keys.

For facial animation, select a character and open **Details → Animations → Blend Shapes**. Switch to **All controllers** to include clips from other controllers. The count shows how many shape channels match the mesh paths and channel IDs on this rig. Use **Blend Shapes only** to keep the body still. The viewer selects this mode automatically when only the shapes match. Choose the clips before adding the rig to the queue and enable rig and animation export.

**AnimationClips + Scene Pose** exports compatible Generic transform tracks from the level, resources and referenced asset files. Tested with Blender 5.3.1 and Unity 2022.3. Select the armature, then choose a saved action in Dope Sheet → Action Editor. Unlink the action before clearing pose transforms. In BLEND, animated Blend Shapes follow the armature action through custom properties and drivers. FBX importers can split mesh and rig tracks. In Blender, pair each shape key action with the armature take of the same name.

Enable **Show potentially incompatible clips** to try a partial match. Explicitly selecting one with at least two matching joints and a rotation track allows it through the 80% export filter. **Rotations only** defaults on below 80% in this mode. It preserves local translations and scales, including root position. Different rest axes can still twist limbs. Check the export log for skipped selections.

Details → Animations shows matching clips and the percentage of bones covered on the primary skin. The dropdown follows the nearest Animator's controller when indexed. Change it to browse other controllers. With no explicit clip selection, export uses the native controller for each primary skin when resolved, otherwise it searches compatible clips. Manual clip selection overrides this before queueing. Full skeletal playback normally requires rotation tracks and at least 80% coverage. Clips shared across characters may appear. Experimental Humanoid playback and export use Avatar joint limits and muscle channels. Only synthetic muscle data has been tested. Humanoid root motion, IK, translations and Animator transitions are unsupported. Export one character at a time for FBX.

In **Game library → Cutscenes · Timeline**, search for a Timeline name, track, bound object or component. Select a director to inspect its saved bindings. Choose the top row to open the director's hierarchy or select a bound track to focus its target. Opening replaces the current scene. You can copy the binding list without opening anything. Prefabs matched only by name are listed last. A missing target may be set at runtime. This view does not run scripts or play a complete Timeline.

Use **FaceOrientation** to inspect geometry without transparency or backface culling. Blue faces point toward the camera and red faces point away. Other modes keep your culling setting. **Export → Flip normals** reverses every face and vertex normal in jobs added after the box is checked. Leave it off for normal exports.

**Statistics** in the status bar counts all loaded objects, including hidden ones. Choose a level to narrow the report. In **Scene assets → Meshes**, switch to **All instances** to search by hierarchy path or object ID (e.g. `#7079`). Hover over a tile for its path.

If a texture uses alpha for other data and the mesh looks transparent, enable **Ignore texture alpha** under the material in Details. This affects all objects sharing the material in the current preview and subsequent exports. The exporter saves an opaque PNG copy and keeps the original texture intact.

## Compatibility

Requires OpenGL 3.3. Targets unpacked Windows player data from Unity 2022.3 and 6000.4. Experimental Unity 2019.1–2019.4 scene support was tested on synthetic fixtures and Bendy Final Hours Demo (2019.4.17f1). All three demo scenes loaded. Ch02 was also verified in Blender via BLEND and FBX. Animation decoding for 2019 is unverified. Tested with builds using 2022.3.62f2 and 6000.4.1f1. Other Unity versions open experimentally with a dismissible warning. Loading may fail or omit objects. The loader still requires little-endian serialized files in formats 17–22. Bundles and runtime-generated content are outside its scope.

The preview approximates shaders using base textures and mip levels. Export uses full-resolution base textures and UV0. Supported texture formats include Alpha8, RGBA32, BGRA32, DXT1, DXT5 and BC7. By default skinned meshes export as static geometry with the scene pose baked where supported. Terrain and game logic are outside this release. Audio playback depends on Windows codecs.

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

При открытии непроверенной версии Unity появится предупреждение. Загрузка продолжится автоматически. Некоторые объекты могут отсутствовать, а несовместимые файлы могут не открыться. Поддерживаются сериализованные файлы форматов 17–22 с порядком байтов little-endian.

В разделе **Вся игра → Катсцены · Timeline** ищите по названию Timeline, дорожки, объекта или компонента. Выберите карточку и нажмите «Скопировать привязки» для получения списка. Первая строка открывает иерархию постановки, остальные позволяют выбрать объект дорожки. При открытии текущая сцена заменяется. В конце списка показаны префабы, найденные только по имени. Если цель не сохранена, игра может назначать её при запуске. Просмотр не запускает скрипты и не воспроизводит Timeline целиком.

Режим **FaceOrientation** показывает геометрию без прозрачности и отсечения. Синим отмечены лицевые стороны, красным обратные. При смене режима снова действует настройка отсечения. **Экспорт → Перевернуть нормали** меняет направление всех граней и вершинных нормалей в новых заданиях. Для обычного экспорта оставьте флажок снятым.

Кнопка **Статистика** внизу окна показывает данные всех открытых уровней или выбранного уровня, включая скрытые объекты. В разделе **Ресурсы сцены → Меши** выберите **Все экземпляры** для поиска по пути или ID объекта, например `#7079`. Наведите курсор на плитку, чтобы увидеть путь.

Если текстура хранит в альфа-канале другие данные и модель просвечивает, включите **Игнорировать альфа-канал** в свойствах материала. Настройка действует на все объекты с этим материалом в текущем просмотре и при последующем экспорте. Для экспорта создаётся непрозрачная копия PNG. Исходная текстура сохраняется без изменений.


Для больших карт выберите в настройках размер текстур сцены 512 или 256 px. Откройте уровень без «Добавить к сцене», затем добавьте остальные. По умолчанию используется 1024 px. Размер зависит от доступных mip-уровней. На экспорт текстур настройка не влияет. Выберите корень уровня в дереве, чтобы увидеть оценку памяти текстур всех уровней или нажать **Выгрузить уровень**. Задания в очереди могут удерживать исходные данные в памяти.

Для запуска нужен **.NET Desktop Runtime 10 x64**. Распакуйте весь архив в папку с правом записи и запустите `UnitySceneExporter.exe`. Для экспорта потребуется Blender.

- Нажмите **Открыть игру** и выберите папку с файлами `levelN`. Переключайте сцены в верхней панели. В стартовой сцене может не быть моделей.
- Выберите объект мышью или через **Outliner**. Клавиша **F** приближает камеру. Для поиска источников звука введите `AudioSource`.
- ПКМ управляет обзором, СКМ сдвигает камеру. В полёте используйте WASD, Q/E для высоты и Shift для ускорения. Колесо меняет скорость полёта или расстояние на орбите.
- В панели **Свойства** можно посмотреть материалы, текстуры и параметры. Потяните за левый край панели, чтобы изменить ширину.
- **Экспорт меша** сохраняет одну модель. **Экспорт ветки** помещает корень в начало координат и сохраняет локальные трансформации потомков. Результат появится в `Exported/<Game_Data>/Meshes/` рядом с программой. Включите «Экспортировать риг». Флажок Bind Pose задаёт исходную позу привязки. Без него исходной станет поза сцены.
- «Анимации + поза сцены» добавляет совместимые клипы Generic и Scene Pose. В Blender выберите арматуру и откройте список действий в Dope Sheet → Action Editor. Перед сбросом позы отвяжите действие крестиком. В FBX выбирайте дорожку арматуры. Возможны клипы других персонажей с общим скелетом. При подборе клипов используется контроллер ближайшего Animator. Без ручного выбора экспорт ищет клипы в родном контроллере, если его удалось прочитать. Экспериментальная поддержка Humanoid проверена на синтетических данных. Для неё нужен Avatar. Для Humanoid пока недоступны движение корня, IK и смещения костей.
- Нужна поддержка OpenGL 3.3. Флажок «Добавлять» позволяет совместить уровни. В списке слева доступны ресурсы загруженных сцен. В окне просмотра H скрывает ветку, / изолирует, Alt+H возвращает видимость.

- В сцене нажмите **Ctrl+Space**, чтобы открыть или закрыть нижнюю панель ресурсов. Двойной щелчок по плитке покажет объект в сцене.
- Вкладка **Ресурсы сцены** показывает ресурсы загруженных сцен. Двойной щелчок открывает плитку, Esc возвращает к списку. Во вкладке **Вся игра** можно искать по файлам игры и сохранять текстуры и аудио отдельно.
- Ctrl+, открывает настройки языка, папки экспорта и пути к Blender. Ctrl+F открывает поиск, Tab скрывает панели, F11 включает полноэкранный режим.

- Для просмотра персонажа без уровня откройте **Вся игра → Открыть игру без сцены → SkinnedMesh** или **Prefab**. Открытие в 3D заменяет текущую сцену. Во вкладке «Вся игра» включите «Найти клипы выбранного персонажа». Выберите нужные клипы до добавления рига в очередь. Без ручного выбора программа использует клипы контроллера, если он найден. Иначе она подбирает клипы по скелету.
- Для чужой анимации включите «Показать потенциально несовместимые». При совпадении ниже 80% выберите клип вручную. Нужны минимум две совпавшие кости и дорожка вращения. Режим «Только вращения» сохраняет локальные позиции и масштаб костей, включая положение корня. Различия осей костей всё ещё могут исказить позу. В журнале экспорта перечислены пропущенные клипы.
- Для поиска мимики выберите персонажа и откройте **Свойства → Анимации → Blend Shapes**. Чтобы расширить поиск, выберите «Все контроллеры». Числа на плитке показывают, сколько каналов совпало по пути меша и идентификатору формы. Чтобы тело оставалось на месте, включите **«Только Blend Shapes»**. Если подошли только формы, режим включится автоматически.
- Отметьте нужные клипы до добавления рига в очередь и включите экспорт рига и анимаций. В BLEND мимика воспроизводится вместе с действием арматуры. После импорта FBX в Blender для каждой сетки может понадобиться выбрать одноимённое действие Shape Keys.
- Общие PNG находятся в `<папка экспорта>/Exports/`. При переносе FBX сохраните относительное расположение папок. Ранее выгруженные текстуры остаются на месте.

- В панели «Свойства» нажмите «Анимации». Процент на плитке показывает долю совпавших костей основного скелета. Фильтр контроллера меняет список, для экспорта отметьте нужные клипы отдельно. Также можно выбрать персонажа во вкладке «Сцена», затем **Вся игра → Найти клипы выбранного персонажа → Воспроизвести в сцене**. На таймлайне доступны пауза, шаг по кадрам, скорость и скелет. Крестик возвращает исходную позу сцены.

## License

GNU GPL version 3 only (`GPL-3.0-only`). See [LICENSE](LICENSE). Third-party libraries retain their own licenses. The distribution contains no game assets.
