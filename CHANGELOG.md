# Development

## 1.7.0-preview.8 · Facial animation

- Filter AnimationClips by Blend Shapes, Generic or Humanoid β. Clip tiles show the number of matching shape channels across the rig. The Avatar inspector reports mapped Humanoid joints. Muscle playback remains experimental and has only been verified with synthetic muscle tracks.
- Preview and export shape clips without skeletal tracks. For mixed clips, choose **Blend Shapes only** to leave the body still. The export queue remembers this setting per clip. Matching checks both the renderer path and the shape channel.
- Raise the clip size limit from 64 to 256 MiB so long clips such as Henry_Intro can be found. Skip unrelated streamed keys in shape-only mode. Check isolated and combined tracks by reopening BLEND and importing FBX.

## 1.7.0-preview.8 · Мимика

- В списке AnimationClip появились фильтры Blend Shapes, Generic и Humanoid β. Плитки показывают число совпавших каналов мимики по всему ригу. В свойствах Avatar видно, сколько костей удалось сопоставить. Мышечные дорожки Humanoid пока проверены только на тестовых данных.
- Можно просматривать и экспортировать мимику без скелетных дорожек. В смешанном клипе режим «Только Blend Shapes» оставляет тело неподвижным. Очередь сохраняет режим для каждого клипа. При подборе проверяются и путь до меша, и идентификатор формы.
- Лимит размера клипа увеличен с 64 до 256 МиБ. Теперь поиск находит длинные клипы, включая Henry_Intro. При чтении одной мимики пропускаются лишние ключи потоковых дорожек. Добавлена проверка отдельных и совмещённых дорожек при открытии BLEND и импорте FBX.

## 1.7.0-preview.7 · Loading fixes

- Failed level loads now identify the file and clear the failed selection so the same level can be retried immediately. The scanner reports common file and format errors with exit code 1.
- Reset the previous level before opening another game, including games with identical level names. Prevent overlapping opens and stop animation and audio when entering library-only mode.

## 1.7.0-preview.7 · Исправления загрузки

- При ошибке загрузки показывается имя файла. Тот же уровень можно выбрать повторно сразу после исправления файла. Сканер сообщает об ошибках чтения и формата с кодом выхода 1.
- При смене игры сбрасывается выбор уровня, даже если его имя совпадает. Устранена возможность одновременного открытия двух игр. При открытии библиотеки без сцены останавливаются анимация и звук.

## 1.7.0-preview.6 · Experimental Unity versions

- Try loading scenes and prefab hierarchies from unverified Unity versions. A dismissible banner shows the version when opening a game, including library-only mode. The command-line scanner warns on stderr.
- Correct the Unity 2021.3 texture header offset for texture previews and export. File format, size and object boundary checks still apply.

## 1.7.0-preview.6 · Экспериментальная загрузка

- При открытии игры с непроверенной версией Unity появляется предупреждение. Загрузка сцен и префабов продолжается автоматически. Закрытое предупреждение для той же версии не повторяется до следующего открытия игры.
- Исправлено чтение текстур Unity 2021.3 для просмотра и экспорта. Проверки формата файлов, размеров и границ объектов сохранены.

## 1.7.0-preview.5 · Game library selection

- Fixed a stale selection when switching from a scored AnimationClip to Timeline or another category. Changing rig compatibility no longer breaks the association between a tile, its details and the action button.
- Verified repeated category changes, clearing results by search and opening the selected director without adding the old clip to the export selection.

## 1.7.0-preview.5 · Выбор ресурсов игры

- Исправлено зависание панели свойств после перехода от AnimationClip с оценкой совместимости к катсценам или другой категории. При пересчёте совпадения с ригом выделение, свойства и кнопка действия сохраняют связь с одной карточкой.
- Проверены повторные переходы между категориями, поиск без результатов и открытие постановки без добавления старого клипа в экспорт.

## 1.7.0-preview.4 · Cutscene browser

- Game library indexes PlayableDirector components and follows references to Timeline assets. Filter by timeline, host, track, component, target or source file.
- Inspect saved track bindings, copy a report or open the associated hierarchy with the target selected. Tracks without saved targets remain listed.
- Prefab names containing Cutscene or Cinematic are shown separately when their hierarchy has no indexed director. These are possible matches only. Runtime bindings and full Timeline playback are outside this preview.

## 1.7.0-preview.4 · Катсцены

- Во вкладке «Вся игра» появилась категория «Катсцены · Timeline». Поиск учитывает название постановки, владельца PlayableDirector, дорожки, компоненты, привязанные объекты и имена файлов.
- Список привязок можно скопировать. При открытии постановки или цели дорожки загружается соответствующая иерархия. Дорожки без сохранённой цели остаются в списке.
- Префабы со словами Cutscene и Cinematic без найденного в ветке PlayableDirector помечены как совпадения по имени. Воспроизведение Timeline целиком и назначение привязок игровым кодом не поддерживаются.

## 1.7.0-preview.3 · Face orientation

- Correct triangle winding when converting Unity axes to Blender. Preserve source vertex normals when available. Negative object and parent scales remain in the hierarchy. The Unreal profile keeps its previous winding correction.
- FaceOrientation displays both sides with a blue/red legend, including when culling is enabled. Picking follows the diagnostic view.
- Flip normals is optional and captured per export job. Reversing triangles also reverses custom normals and keeps UVs attached to their vertices.

## 1.7.0-preview.3 · Ориентация граней

- Исправлен порядок вершин при переводе координат Unity в Blender. При наличии вершинных нормалей они передаются в модель. Отрицательный масштаб объектов и родителей сохраняется в иерархии. В профиле Unreal сохранена существующая поправка.
- FaceOrientation показывает обе стороны граней с цветовой подсказкой даже при включённом отсечении. В этом режиме можно выбирать и обратные стороны.
- Флажок «Перевернуть нормали» запоминается для каждого нового задания. При перевороте меняются порядок вершин и направление нормалей, сохраняется привязка UV.

## 1.7.0-preview.2 · Scene statistics and mesh instances

- Select a level or all loaded levels and copy counts of objects, meshes, vertices, triangles, materials, textures, lights, audio clips and mesh errors. Compare unique geometry with all instances.
- Switch between unique meshes and individual objects without clearing search. Find a placement by path or #ID and jump to that exact instance.
- Optionally ignore texture alpha per shared material in the viewport and new Blender/FBX exports. Existing exports and texture files remain unchanged.

## 1.7.0-preview.2 · Статистика сцен и экземпляры мешей

- Для одного уровня или всех открытых сцен доступен отчёт с копированием. Вершины и треугольники подсчитываются отдельно для уникальной геометрии и всех экземпляров. Отображается число ошибок загрузки мешей.
- В каталоге мешей можно переключаться между уникальными моделями и экземплярами с сохранением поиска. Доступны поиск по пути и #ID и переход к конкретному объекту.
- В свойствах общего материала можно отключить альфа-канал для просмотра и нового экспорта в Blender и FBX. Старые файлы и текстуры не меняются.

## 1.7.0-preview.1 · Multi-level memory usage

- Share source geometry, textured materials and decoded scene previews across added levels. Keep per-instance poses and static batch slices separate. Reuse identical preview pixels without merging export sources.
- Choose a scene preview mip target of 1024, 512 or 256 px. Full-resolution exports are independent. Unload a level from its root in Details and inspect estimated RGBA8 texture storage including mipmaps across the workspace.
- Общий кэш геометрии, текстурированных материалов и превью для добавленных уровней. Скиннинг и части статических мешей сохраняются отдельно. Одинаковые пиксели превью используют одну текстуру, исходные файлы для экспорта остаются раздельными.
- Размер превью 1024, 512 или 256 px выбирается в настройках и применяется при следующем открытии без добавления. В свойствах корня уровня доступны выгрузка и оценка объёма текстур всех открытых уровней с учётом mip-уровней.

## 1.6.1 · Unreal FBX face orientation

- Reverse triangle winding in the Unreal profile to compensate for the reflected coordinate basis. Preserve imported smoothing normals and UV assignments. Re-export affected FBX files before reimporting them into Unreal.
- Исправлено направление граней статических и скелетных мешей в профиле Unreal. Сохранены нормали сглаживания и привязка UV. Для старых FBX повторите экспорт и импорт в Unreal.

## 1.6.0 · Characters and animation

- Browse prefab hierarchies and skinned meshes without opening a level. Search the game library by controller and bone coverage, play clips on the timeline and isolate the rig. The scene content drawer opens with Ctrl+Space.
- Export shared armatures with bind or scene pose, Generic actions and relative shape keys. Compatible skeletal clips animate Blend Shape weights in the viewport, BLEND and FBX. Tested with Blender 5.3.1.
- Manually selected partial matches can bypass the automatic 80% cutoff. Rotations only preserves bone lengths by ignoring translation and scale tracks. Queue entries remember per-clip settings. The export log names skipped selections.
- Read packed continuous and discrete stream counts in Unity 6000.4. Humanoid muscle conversion remains experimental. Root motion and IK for Humanoid, standalone facial clips and full Timeline playback remain unsupported.

- Просмотр префабов без открытия уровня, поиск по контроллеру и совпадению костей, таймлайн, изоляция рига и нижняя панель ресурсов по Ctrl+Space.
- Экспорт общей арматуры с позой привязки или позой сцены, действиями Generic и ключами формы. Веса Blend Shapes из совместимых скелетных клипов воспроизводятся в просмотрщике, BLEND и FBX. Проверено в Blender 5.3.1.
- Для вручную выбранных частичных совпадений можно обойти автоматический порог 80%. «Только вращения» сохраняет длину костей. Очередь запоминает режим каждого клипа. В журнале указаны пропуски.
- Исправлено чтение счётчиков непрерывных и дискретных дорожек Unity 6000.4. Humanoid остаётся экспериментальным. Для него пока нет IK и движения корня. Отдельные клипы мимики и постановки Timeline целиком не поддерживаются.

## 1.6.0-preview.12 · Skinning and clip diagnostics

- Keep intermediate transforms between weighted joints of a skin even when helpers have no standard bone prefix. Stop at Animator boundaries. The viewport and exporter share the resulting hierarchy.
- Skin imported normals in the scene pose and at playback time. Meshes without normals keep geometric shading. Solo mode skips updates for excluded parts and resynchronizes them when switched off while paused.
- The clip inspector reports membership when a nonempty native controller list was resolved. A matching skeleton alone does not guarantee a compatible pose. Tested Run and Attack_V1_New on Player_Audrey, including BLEND and FBX readback in Blender 5.3.1.
- Просмотрщик и экспортёр сохраняют промежуточные узлы между костями одного меша даже без стандартных префиксов. Поиск останавливается на границе Animator.
- Нормали меша следуют за костями при просмотре позы и анимации. Если исходных нормалей нет, используется геометрия граней. В режиме «Только риг» исключённые части пропускаются и синхронизируются при отключении режима даже на паузе.
- В сведениях о клипе видно, входит ли он в найденный список клипов контроллера персонажа. Проверены Run и Attack_V1_New у Player_Audrey, включая повторное открытие BLEND и FBX в Blender 5.3.1.

## 1.6.0-preview.11 · Workspace and Content Drawer

- The viewport now shares one adjustable right column with the Outliner and Details stacked vertically. Drag the dividers to resize the panels or detach either panel. Rig and animation options are grouped in Details.
- Press Ctrl+Space in Scene to search the current scene's assets without leaving the viewport. Double-click or press Enter to locate an object. Open the full catalog for multi-selection.
- Scene assets and Game library have distinct labels in English and Russian. Export settings sit beside the queue. Both themes now cover the navigation, dropdowns and scrollbars.
- «Структура сцены» и «Свойства» расположены друг над другом справа. Перетащите разделители для изменения размеров или открепите любую из панелей. Параметры рига и анимаций собраны в «Свойствах».
- Ctrl+Space открывает нижнюю панель с поиском по ресурсам сцены. Двойной щелчок или Enter переводит камеру к объекту. Для множественного выбора откройте «Весь каталог».
- «Ресурсы сцены» и «Вся игра» разделяют открытые уровни и каталог игры. Параметры экспорта видны рядом с очередью. Обновлены навигация, выпадающие списки и полосы прокрутки в обеих темах.

## 1.6.0-preview.10 · Isolated animation playback

- Solo rig defaults on during playback. It isolates the animated skins and suppresses inactive variants and shadow casters when active meshes are available. Toggle it off for scene context. The export selection stays unchanged.
- Generic Euler tracks now compare XYZ and ZXY against reference joint rotations at the start, midpoint and end. The preview and Blender exporter keep one order throughout the clip. This is a heuristic. Verified Run and Attack_V1_New on Audrey in BLEND and FBX.
- «Только риг» включён по умолчанию во время просмотра клипа. Скройте окружение, неактивные варианты и теневые копии или верните всю сцену одним переключателем. Состав экспорта сохраняется.
- Для дорожек Эйлера Generic просмотрщик и экспортёр выбирают XYZ или ZXY по близости к исходным поворотам костей в трёх точках клипа. Порядок определяется приближённо. Проверены Run и Attack_V1_New у Одри в BLEND и FBX.

## 1.6.0-preview.9 · Animator and experimental Humanoid

- Inspector → Animations follows the nearest serialized Animator controller. Automatic export uses its referenced clips for each primary skin. Explicit selections override that choice. Unresolved controllers retain the skeleton search.
- Humanoid β uses Avatar paths, axes and limits to convert body and finger muscle tracks to approximate joint rotations for preview, BLEND and FBX. Tested with synthetic muscle data only. Requires mapped bones and a readable clip. No root motion, IK, translation channels or controller transitions.
- «Анимации» подбирает контроллер ближайшего Animator. Экспорт учитывает его ссылки для каждого основного меша. Ручной выбор клипов имеет приоритет. Если контроллер не найден, остаётся поиск по скелету.
- Humanoid β приближённо восстанавливает вращения тела и пальцев по Avatar для просмотра и экспорта в BLEND и FBX. Проверено на синтетических мышечных дорожках. Нужны привязанные кости и читаемый клип. Движение корня, IK, смещения и переходы контроллера не реализованы.

## 1.6.0-preview.8 · Depth and opaque textures

- Depth-writing materials without a Standard shader _Mode now tolerate small compression errors in otherwise opaque alpha channels. Verified both cutouts in Final Hours Demo Menu. Ch01 decals and cobwebs still use blending.
- Исправлено перекрытие объектов в Final Hours Demo. Если материал записывает глубину и не содержит _Mode, небольшие погрешности сжатия альфа-канала больше не отправляют непрозрачный меш в прозрачный проход. Проверены обе фигуры в Menu, декали и паутина в Ch01.

## 1.6.0-preview.7 · Euler rotations and Unity 2019 scenes

- Generic clips now apply ZXY Euler rotations in playback and Blender Actions, including FBX export. Global ranks filtered clips by bone coverage, warns on incomplete matches and lists indexed controllers referencing each clip. Shared bone names alone cannot confirm the intended character.
- Experimental Unity 2019.1–2019.4 support for unpacked scenes and Global assets covers renderer offsets, materials, lights and 32-bit mesh and texture streaming offsets. Verified Menu, Ch01 and Ch02 in Bendy Final Hours Demo (2019.4.17f1). Both BLEND and FBX retained all 103 Ch02 mesh instances. Downward Fall remains unverified.
- В просмотре и экспорте Generic-клипов учитываются углы Эйлера ZXY. В Global выше идут клипы с большим числом совпавших костей. В карточке видны связанные контроллеры и предупреждение о неполном совпадении. Общие имена костей могут встречаться у разных персонажей.
- Добавлено экспериментальное чтение распакованных сцен Unity 2019.1–2019.4. Учтены отличия рендереров, материалов, света и потоковых данных мешей и текстур. Проверены Menu, Ch01 и Ch02 в Bendy Final Hours Demo (2019.4.17f1). В BLEND и FBX сохранились все 103 экземпляра мешей Ch02. Downward Fall пока не проверена.

## 1.6.0-preview.6 · Character matching

- Inspector → Animations opens Global for the selected character. Compatibility uses the largest connected skin and its ancestor bones. Tiles show the share of matched bones. Filter by indexed Animator Controller references or include potentially incompatible clips.
- Face, eye, hair and jaw meshes sharing a skeleton now follow the same playback clock even when a clip has no direct tracks for them. Branch export checks the primary skin. Partial preview does not relax export checks.
- Inspector → Анимации открывает подбор клипов по основному скелету. Плитки показывают процент совпадения костей. Добавлены фильтр Animator Controller и показ потенциально несовместимых клипов.
- При просмотре части персонажа с общим скелетом двигаются синхронно. Экспорт ветки проверяет основной меш. Показ частичных совпадений не отменяет проверку при экспорте.

## 1.6.0-preview.5 · Global gallery

- Global uses a virtualized tile grid with the same three sizes as Assets. Previews load on demand for meshes, textures, materials and skinned renderers. Prefabs use the first available mesh renderer. Other assets show type icons.
- Global показывает плитки с тремя размерами, общими с Assets. Миниатюры подгружаются при прокрутке. Для префаба показывается первый найденный меш. Двойной щелчок открывает префаб или меш с ригом в сцене.

## 1.6.0-preview.4 · Animation playback

- Play compatible Generic AnimationClips directly in the viewport. Scrub or step through frames, change speed from 0.25× to 2× and overlay skeleton lines. Closing playback restores the original geometry. The preview leaves queued exports untouched.
- Global resets its type filter when switching games. Clip matching uses bone paths. Characters with a common skeleton may share results. Humanoid muscle curves and animated shape keys remain unsupported.
- Воспроизведение совместимых AnimationClip в сцене, перемотка, покадровый шаг, скорость 0,25–2× и отображение скелета. После закрытия таймлайна восстанавливается исходная геометрия. Очередь экспорта не меняется.
- При смене игры сбрасывается фильтр типа в Global. Поиск по путям костей может показывать клипы персонажей с общим скелетом. Анимация весов морфов и Humanoid пока не поддерживаются.

## 1.6.0-preview.3 · Global characters and shared textures

- Browse prefab roots and skinned renderers from unpacked asset files without opening a level. Inspect Avatar and AnimatorController metadata. Filter Generic clips by rig and choose a subset per export job.
- Share PNG files in the Exports directory across games and export profiles. Reuse byte-identical images, suffix conflicting names and preserve relative FBX paths. BLEND still packs images.
- В Global можно открыть иерархию префаба из .assets без загрузки уровня, найти клипы по скелету и выбрать их для очереди. Для Avatar и AnimatorController доступны сведения о ресурсах.
- Общая папка Exports используется для PNG из Global, Blender и Unreal. Одинаковые файлы используются повторно, одноимённые с разным содержимым получают суффиксы. Изображения в BLEND остаются упакованными.

## 1.6.0-preview.2 · Bind Pose and AnimationClip

- Restore bind geometry and bone transforms, or choose the scene pose. Rig options persist between runs and are captured per job.
- Export supported Unity 2022.3 Generic position, quaternion and scale curves to Blender Actions and FBX takes. The export log lists actions, including Scene Pose. Bone-path matching is approximate. No Humanoid retargeting or animated shape weights.
- Добавлен выбор исходной позы привязки или позы сцены. Настройки рига запоминаются и сохраняются в заданиях очереди.
- Совместимые клипы Generic из Unity 2022.3 экспортируются в Actions и FBX. Список действий доступен в журнале экспорта. Подбор по путям костей приблизительный. Humanoid и анимация весов морфов пока не поддерживаются.

## 1.6.0-preview.1 · Inspector and Blend Shapes

- Settings → Export controls the Inspector button. Queue the selection, export it immediately, or open the queue (default). Quick actions use a branch for scene parents and a single mesh in Assets. Immediate export leaves queued jobs intact.
- Inspector lists Blend Shape frames and their full weights. FBX and BLEND export sparse position offsets as relative shape keys in the mesh pose. Multi-frame channels become separate keys. Normal and tangent deltas, animated weights and clip playback are not included.
- Verified 15 shape keys and one armature after opening BLEND and importing FBX in Blender 5.3.1.

- Настройки → Экспорт задают действие кнопки Inspector. Добавляйте в очередь, экспортируйте сразу или открывайте меню очереди (по умолчанию). Для родителя в сцене берётся ветка, в Assets — отдельный меш. Быстрый экспорт оставляет очередь без изменений.
- Inspector показывает кадры Blend Shapes и их полные веса. В FBX и BLEND переносятся смещения вершин в позе модели. Кадры одного канала становятся отдельными ключами. Изменения нормалей и тангенсов, анимация весов и воспроизведение клипов пока не поддерживаются.

# Changelog

## 1.5.0 · Rendering and camera

### Viewport and camera

- Choose Unlit, Lit, Scene, Wireframe, MatCap or Normals. Click an axis to align the camera, click again to reverse. Export a clean PNG at the selected width.
- Configure MSAA, anisotropic filtering and preview fog. Flight now follows the render cycle. Turning preserves camera position.
- Lit and Scene approximate common normal, metallic, smoothness, roughness, emission and AO maps. Fixed unwanted glow from inactive emission colors. Scene reads baked color lightmaps with per-instance atlas coordinates.
- Material maps use additional memory. Custom shaders, directional lightmaps and shadow masks are not reproduced exactly. Preview toggles do not affect export.

### Окно просмотра и камера

- Добавлены Wireframe, MatCap и Normals. Щелчок по оси выравнивает камеру, повторный меняет сторону. PNG сохраняет кадр без интерфейса и выделения.
- В настройках доступны MSAA, анизотропная фильтрация и туман. Полёт синхронизирован с отрисовкой, поворот сохраняет положение камеры.
- Lit и Scene учитывают карты нормалей, металличности, гладкости, шероховатости, свечения и AO. Исправлен пересвет от неактивного цвета свечения. Scene использует запечённый цветовой свет с координатами атласа каждого экземпляра.
- Карты требуют дополнительной памяти. Игровые шейдеры воспроизводятся приблизительно, направленные карты и маски теней не поддерживаются. Настройки предпросмотра не влияют на экспорт.

## 1.4.1 · Unreal Engine

Choose **Export → Unreal Engine 4 / 5** before adding jobs. FBX only, via Blender. Output goes to `<root>/<game>_Data/Unreal/Meshes` with relative texture folders. Import at scale 1 with default axes. Unity +Z becomes Unreal +X, +X becomes +Y, and +Y becomes +Z. One Unity unit becomes 100 cm. The root is centered. Mesh-only export uses local coordinates. Branch export retains child transforms. Rig uses the scene pose.

For static meshes, Lightmap UV creates a second channel when missing. UCX generates a single convex hull per solid mesh, which can fill openings. This is not a copy of the game's colliders. In UE 5.6 use the legacy FBX importer for UCX. The default Interchange import missed the test hull. Some skeletal imports trigger automatic bind pose reconstruction. Check deformation before using them in production. Base textures only. No animation export yet.

**Экспорт → Unreal Engine 4 / 5** выбирается до добавления в очередь. Требуется Blender. Импортируйте FBX с масштабом 1 и стандартными осями. Для рига включите «Риг · поза сцены». Для статических моделей Lightmap UV создаёт недостающий второй канал. UCX строит одну выпуклую оболочку, поэтому проёмы могут закрыться. В UE 5.6 для UCX используйте классический FBX Importer. Interchange пропустил тестовую коллизию. При автоматическом восстановлении позы привязки проверьте деформацию скелета. Экспортируются базовые текстуры, без анимаций.

Static batches can share geometry while keeping separate per-instance normals and lightmap UVs. Статические меши сохраняют собственные нормали и UV2 при повторном использовании геометрии.

## 1.5.0-preview.3 · Camera

Flight follows the render cycle. Camera turns preserve the eye position and drag events share a redraw. Long frames contribute at most 50 ms of movement. Automated tests checked travel and stopping in Old Studio and PAPERHEAD level6. Visual smoothness still needs review.

Полёт синхронизирован с отрисовкой. Поворот сохраняет позицию камеры, несколько движений мыши объединяются в один кадр. Шаг перемещения ограничен 50 мс. Автотесты проверили пройденное расстояние и остановку, плавность ещё нужно оценить визуально.

## 1.5.0-preview.2 · Materials and lightmaps

Lit and Scene support common Unity normal, metallic, smoothness, roughness, emission and ambient occlusion maps. Toggle Material maps below the viewport. Scene can also display baked color lightmaps using the renderer index, UV2 (fallback UV0) and per-instance atlas transform. The baked lighting option is disabled when no usable map is found. Custom shaders are approximated. No directional lightmaps, shadow masks or screen-space AO. Material previews use additional RAM and GPU memory. The toggles affect rendering, not asset loading or FBX / BLEND export.

В Lit и Scene доступны карты материалов. Для сравнения включите и выключите их под окном просмотра. В Scene отдельно включается запечённый свет, если у уровня есть подходящая карта. Для проверки используйте PAPERHEAD level6, BatIM level6 и BATDR Old Studio (динамическое освещение). Поддержаны цветовые карты освещения и AO из текстур. Направленные карты, маски теней и экранное затенение не реализованы. Отображение игровых шейдеров приближённое. Переключатели не выгружают карты из памяти и не влияют на экспорт.

## 1.5.0-preview.1 · Rendering

Choose Unlit, Lit, Scene, Wireframe, MatCap or Normals in the viewport. Normals displays world-space face normals. Settings controls MSAA, anisotropic filtering and preview fog for Lit and Scene. GPU limits apply. Use the axis labels below the view to align or reverse the camera. PNG renders the viewport at the selected width with its original aspect ratio, without UI or selection tint.

В списке над сценой появились Wireframe, MatCap и Normals (нормали граней в мировых координатах). В настройках доступны MSAA, анизотропная фильтрация и туман для Lit и Scene. Клик по оси под окном просмотра выравнивает камеру, повторный клик меняет сторону. PNG сохраняет кадр без интерфейса и подсветки выделения.

**Known issue / Известная проблема** — Overbright surfaces in Old Studio can occur with Material maps enabled. При пересветах в Old Studio отключите «Карты материалов».

## 1.4.1-preview.1 · Unreal Engine

Choose **Export → Unreal Engine 4 / 5** before adding jobs. FBX only, via Blender. Output goes to `<root>/<game>_Data/Unreal/Meshes` with relative texture folders. Import at scale 1 with default axes. Unity +Z becomes Unreal +X, +X becomes +Y, and +Y becomes +Z. One Unity unit becomes 100 cm. The root is centered. Mesh-only export uses local coordinates. Branch export retains child transforms. Rig uses the scene pose.

For static meshes, Lightmap UV creates a second channel when missing. UCX generates a single convex hull per solid mesh, which can fill openings. This is not a copy of the game's colliders. In UE 5.6 use the legacy FBX importer for UCX. The default Interchange import missed the test hull. Some skeletal imports trigger automatic bind pose reconstruction. Check deformation before using them in production. Base textures only. No animation export yet.

**Экспорт → Unreal Engine 4 / 5** выбирается до добавления в очередь. Требуется Blender. Импортируйте FBX с масштабом 1 и стандартными осями. Для рига включите «Риг · поза сцены». Для статических моделей Lightmap UV создаёт недостающий второй канал. UCX строит одну выпуклую оболочку, поэтому проёмы могут закрыться. В UE 5.6 для UCX используйте классический FBX Importer. Interchange пропустил тестовую коллизию. При автоматическом восстановлении позы привязки проверьте деформацию скелета. Экспортируются базовые текстуры, без анимаций.




## [1.4.0](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0)

### Changes

- Open Global to index game resources on demand. Search by resource name or source file and narrow results by type. The index reports skipped files.
- Save a texture as PNG or extract audio directly. A standalone mesh can be added to the export queue without materials. Use the scene object for material assignments.
- Nearly opaque texture atlases write depth again. This reduces cases where distant geometry shows through solid surfaces.
- Use **Только активные** to hide inactive scene objects. Turn it off when inspecting alternate scene states or looking for missing geometry.
- Select a hidden branch in the hierarchy and show it individually. Other hidden branches can stay hidden.
- Adding a level keeps existing GPU buffers and reuses shared texture previews. Large combinations of levels can still consume substantial memory.
- Resize gallery tiles, filter meshes by triangle count and textures by longest edge in pixels. Browse placements of the same mesh to locate a specific instance.
- Save camera or object bookmarks for a level. Returning restores the view, navigation mode and flight speed.
- Switch between English and Russian in Settings. Optional Russian hints work in hierarchy, Assets and Global searches. Original names remain intact in files, exports and clipboard text.
- Extend `names.ru.txt` beside the executable with UTF-8 entries such as `door frame=дверная коробка`. Restart to apply changes.
- Click ↗ to detach the Hierarchy or Assets sidebar and Inspector into separate windows. Move them to another display to free viewport space.
- Close a detached window or click ↙ to dock it. Window positions are remembered for the current session.

### Что изменилось

- Во вкладке Global запустите индексацию ресурсов игры. Ищите по имени ресурса или исходному файлу и фильтруйте по типу. Счётчик показывает ошибки чтения.
- Сохраняйте текстуры в PNG и извлекайте аудио отдельно. Меш из Global добавляется в очередь без материалов. Для сохранения привязок выбирайте объект в сцене.
- Для почти непрозрачных атласов восстановлена запись глубины. Это уменьшает просвечивание дальних объектов сквозь сплошные поверхности.
- Флажок **Только активные** скрывает неактивные объекты. Снимите его для поиска пропавшей геометрии и просмотра альтернативных состояний сцены.
- Выберите скрытую ветку в иерархии и верните её видимость отдельно. Остальные скрытые ветки можно оставить выключенными.
- При добавлении уровня сохраняются GPU-буферы предыдущих сцен и повторно используются общие текстуры предпросмотра. Одновременная загрузка множества уровней всё ещё требует много памяти.
- Меняйте размер плиток, фильтруйте меши по числу треугольников, текстуры по длине большей стороны. Список размещений помогает найти нужный экземпляр меша.
- Сохраняйте закладки камеры и объектов для уровня. При возврате восстанавливаются ракурс, режим навигации и скорость полёта.
- Выбирайте русский или английский в настройках. Русские подсказки работают в поиске по иерархии, Assets и Global. Имена в файлах, экспорте и буфере обмена сохраняются.
- Добавьте в `names.ru.txt` рядом с программой строку `door frame=дверная коробка` в UTF-8. После перезапуска ищите `SM_DoorFrame_01` по переводу или исходному имени.
- Нажмите ↗, чтобы вынести боковую панель Hierarchy или Assets и Inspector в отдельные окна. Их можно перенести на второй монитор.
- Закройте отдельное окно или нажмите ↙ для возврата панели. Программа запоминает положение окон до конца сеанса.

## [1.4.0-preview.6](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0-preview.6)

### Changes

- Click ↗ to detach the Hierarchy or Assets sidebar and Inspector into separate windows. Move them to another display to free viewport space.
- Close a detached window or click ↙ to dock it. Window positions are remembered for the current session.

### Что изменилось

- Нажмите ↗, чтобы вынести боковую панель Hierarchy или Assets и Inspector в отдельные окна. Их можно перенести на второй монитор.
- Закройте отдельное окно или нажмите ↙ для возврата панели. Программа запоминает положение окон до конца сеанса.

## [1.4.0-preview.5](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0-preview.5)

### Changes

- Switch between English and Russian in Settings. Optional Russian hints work in hierarchy, Assets and Global searches. Original names remain intact in files, exports and clipboard text.
- Extend `names.ru.txt` beside the executable with UTF-8 entries such as `door frame=дверная коробка`. Restart to apply changes.

### Что изменилось

- Выбирайте русский или английский в настройках. Русские подсказки работают в поиске по иерархии, Assets и Global. Имена в файлах, экспорте и буфере обмена сохраняются.
- Добавьте в `names.ru.txt` рядом с программой строку `door frame=дверная коробка` в UTF-8. После перезапуска ищите `SM_DoorFrame_01` по переводу или исходному имени.

## [1.4.0-preview.4](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0-preview.4)

### Changes

- Resize gallery tiles, filter meshes by triangle count and textures by longest edge in pixels. Browse placements of the same mesh to locate a specific instance.
- Save camera or object bookmarks for a level. Returning restores the view, navigation mode and flight speed.

### Что изменилось

- Меняйте размер плиток, фильтруйте меши по числу треугольников, текстуры по длине большей стороны. Список размещений помогает найти нужный экземпляр меша.
- Сохраняйте закладки камеры и объектов для уровня. При возврате восстанавливаются ракурс, режим навигации и скорость полёта.

## [1.4.0-preview.3](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0-preview.3)

### Changes

- Select a hidden branch in the hierarchy and show it individually. Other hidden branches can stay hidden.
- Adding a level keeps existing GPU buffers and reuses shared texture previews. Large combinations of levels can still consume substantial memory.

### Что изменилось

- Выберите скрытую ветку в иерархии и верните её видимость отдельно. Остальные скрытые ветки можно оставить выключенными.
- При добавлении уровня сохраняются GPU-буферы предыдущих сцен и повторно используются общие текстуры предпросмотра. Одновременная загрузка множества уровней всё ещё требует много памяти.

## [1.4.0-preview.2](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0-preview.2)

### Changes

- Nearly opaque texture atlases write depth again. This reduces cases where distant geometry shows through solid surfaces.
- Use **Только активные** to hide inactive scene objects. Turn it off when inspecting alternate scene states or looking for missing geometry.

### Что изменилось

- Для почти непрозрачных атласов восстановлена запись глубины. Это уменьшает просвечивание дальних объектов сквозь сплошные поверхности.
- Флажок **Только активные** скрывает неактивные объекты. Снимите его для поиска пропавшей геометрии и просмотра альтернативных состояний сцены.

## [1.4.0-preview.1](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.4.0-preview.1)

### Changes

- Open Global to index game resources on demand. Search by resource name or source file and narrow results by type. The index reports skipped files.
- Save a texture as PNG or extract audio directly. A standalone mesh can be added to the export queue without materials. Use the scene object for material assignments.

### Что изменилось

- Во вкладке Global запустите индексацию ресурсов игры. Ищите по имени ресурса или исходному файлу и фильтруйте по типу. Счётчик показывает ошибки чтения.
- Сохраняйте текстуры в PNG и извлекайте аудио отдельно. Меш из Global добавляется в очередь без материалов. Для сохранения привязок выбирайте объект в сцене.

## [1.3.0](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.3.0)

### Changes

- Home remembers recent games and levels. Scene and Assets share the loaded scene. Use Ctrl+F to search, Tab to hide panels and F11 for fullscreen. Recent paths, favorites and window sizes are stored locally in `library.json`.
- Assets generates textured mesh thumbnails on demand. Double-click or press Enter to inspect a tile, Esc to return. Ctrl and Shift select multiple meshes.
- Queue FBX or BLEND jobs in Export. Each job remembers its format, rig, texture, lighting and output settings until the app closes. Ctrl+E exports a mesh immediately, Ctrl+Shift+E exports a branch.
- Static batches reuse matching local geometry with identical indices and UVs within 0.0001 units. Assets shows the first instance per mesh. Scene retains every placement and its materials.

### Что изменилось

- Home запоминает игры и последние уровни. Scene и Assets используют общую сцену. Ctrl+F открывает поиск, Tab скрывает панели, F11 включает полный экран. История, избранное и размеры окон хранятся локально в `library.json`.
- Assets создаёт миниатюры мешей с текстурами по мере просмотра. Двойной щелчок или Enter открывает модель, Esc возвращает к плиткам. Ctrl и Shift позволяют выделять несколько мешей.
- В Export добавляйте задания FBX или BLEND. Формат, риг, текстуры, свет и папка фиксируются при добавлении. Очередь хранится до выхода. Ctrl+E сразу экспортирует меш, Ctrl+Shift+E — ветку.
- Совпадающая локальная геометрия статических батчей используется повторно при одинаковых индексах и совпадении UV с допуском 0,0001. В Assets виден первый экземпляр меша, в Scene сохранены все размещения и материалы.

## [1.3.0-night.2](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.3.0-night.2)

### Changes

- Home remembers recent games and levels. Scene and Assets share the loaded scene. Use Ctrl+F to search, Tab to hide panels and F11 for fullscreen. Recent paths, favorites and window sizes are stored locally in `library.json`.
- Assets generates textured mesh thumbnails on demand. Double-click or press Enter to inspect a tile, Esc to return. Ctrl and Shift select multiple meshes.
- Queue FBX or BLEND jobs in Export. Each job remembers its format, rig, texture, lighting and output settings until the app closes. Ctrl+E exports a mesh immediately, Ctrl+Shift+E exports a branch.

### Что изменилось

- Home запоминает игры и последние уровни. Scene и Assets используют общую сцену. Ctrl+F открывает поиск, Tab скрывает панели, F11 включает полный экран. История, избранное и размеры окон хранятся локально в `library.json`.
- Assets создаёт миниатюры мешей с текстурами по мере просмотра. Двойной щелчок или Enter открывает модель, Esc возвращает к плиткам. Ctrl и Shift позволяют выделять несколько мешей.
- В Export добавляйте задания FBX или BLEND. Формат, риг, текстуры, свет и папка фиксируются при добавлении. Очередь хранится до выхода. Ctrl+E сразу экспортирует меш, Ctrl+Shift+E — ветку.

## [1.2.0](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.2.0)

### Changes

- Choose Scene alongside Unlit and Lit. Adjust exposure in EV and select a light in the Lights catalog to inspect its parameters.
- Each draw uses up to eight nearby lights. Area lights behave like points. Baked lighting, shadows and game post-processing are unavailable in this build.
- Branch exports include Blender lights with approximate power conversion. Check brightness in Blender after importing.
- Open ⚙ or Ctrl+, to set the theme, horizontal field of view, export folder and Blender executable. Clear the paths to restore automatic detection and the default output folder.
- Backface culling affects both drawing and mouse picking. Leave it off for two-sided surfaces. Preferences persist in `%LOCALAPPDATA%\UnitySceneExporter\settings.json`.

### Что изменилось

- Выберите Scene в дополнение к Unlit и Lit. Настройте экспозицию в EV и выберите источник в Lights для просмотра его параметров.
- На один вызов отрисовки приходится до восьми ближайших источников. Площадные источники отображаются как точечные. Запечённый свет, тени и игровая постобработка в этой версии отсутствуют.
- При экспорте ветки в Blender переносятся источники света. Мощность пересчитывается приблизительно, поэтому проверьте яркость после импорта.
- Откройте ⚙ или Ctrl+, для выбора темы, горизонтального угла обзора, папки экспорта и пути к Blender. Очистите пути, чтобы вернуть автоматический поиск Blender и стандартную папку.
- Отсечение обратных граней влияет на отрисовку и выбор мышью. Для двусторонних поверхностей отключите его. Параметры сохраняются в `%LOCALAPPDATA%\UnitySceneExporter\settings.json`.

## [1.2.0-night.2](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.2.0-night.2)

### Changes

- Open ⚙ or Ctrl+, to set the theme, horizontal field of view, export folder and Blender executable. Clear the paths to restore automatic detection and the default output folder.
- Backface culling affects both drawing and mouse picking. Leave it off for two-sided surfaces. Preferences persist in `%LOCALAPPDATA%\UnitySceneExporter\settings.json`.

### Что изменилось

- Откройте ⚙ или Ctrl+, для выбора темы, горизонтального угла обзора, папки экспорта и пути к Blender. Очистите пути, чтобы вернуть автоматический поиск Blender и стандартную папку.
- Отсечение обратных граней влияет на отрисовку и выбор мышью. Для двусторонних поверхностей отключите его. Параметры сохраняются в `%LOCALAPPDATA%\UnitySceneExporter\settings.json`.

## [1.2.0-night.1](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.2.0-night.1)

### Changes

- Choose Scene alongside Unlit and Lit. Adjust exposure in EV and select a light in the Lights catalog to inspect its parameters.
- Each draw uses up to eight nearby lights. Area lights behave like points. Baked lighting, shadows and game post-processing are unavailable in this build.
- Branch exports include Blender lights with approximate power conversion. Check brightness in Blender after importing.

### Что изменилось

- Выберите Scene в дополнение к Unlit и Lit. Настройте экспозицию в EV и выберите источник в Lights для просмотра его параметров.
- На один вызов отрисовки приходится до восьми ближайших источников. Площадные источники отображаются как точечные. Запечённый свет, тени и игровая постобработка в этой версии отсутствуют.
- При экспорте ветки в Blender переносятся источники света. Мощность пересчитывается приблизительно, поэтому проверьте яркость после импорта.

## [1.1.0](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.1.0)

### Changes

- OpenGL 3.3 keeps geometry and textures on the GPU. Use H to hide a branch, / to isolate it and Alt+H to restore visibility. These shortcuts affect only the preview.
- Load several levels together in world coordinates with **Добавлять**. Inspect meshes, materials, textures and audio from loaded scenes. Selecting an asset takes you to its first owner.
- Enable **Риг · поза сцены** to export one editable armature per shared skeleton. The scene pose becomes the rest pose. Bone orientations and lengths are reconstructed. Unsupported meshes fall back to static geometry.

### Что изменилось

- Геометрия и текстуры остаются в видеопамяти. Нужен OpenGL 3.3. В окне просмотра H скрывает ветку, / изолирует её, Alt+H возвращает видимость. Экспорт сохраняет исходную иерархию.
- Совмещайте уровни в мировых координатах через **Добавлять**. В списках мешей, материалов, текстур и аудио можно выбрать ресурс и перейти к первому использующему его объекту.
- Режим **Риг · поза сцены** создаёт одну арматуру на общий скелет. Поза сцены становится исходной. Длина и ориентация костей восстанавливаются приблизительно. Неподдерживаемые меши экспортируются статически.

## [1.1.0-preview.3](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.1.0-preview.3)

### Changes

- OpenGL 3.3 keeps geometry and textures on the GPU. Use H to hide a branch, / to isolate it and Alt+H to restore visibility. These shortcuts affect only the preview.
- Load several levels together in world coordinates with **Добавлять**. Inspect meshes, materials, textures and audio from loaded scenes. Selecting an asset takes you to its first owner.
- Enable **Риг · поза сцены** to export one editable armature per shared skeleton. The scene pose becomes the rest pose. Bone orientations and lengths are reconstructed. Unsupported meshes fall back to static geometry.

### Что изменилось

- Геометрия и текстуры остаются в видеопамяти. Нужен OpenGL 3.3. В окне просмотра H скрывает ветку, / изолирует её, Alt+H возвращает видимость. Экспорт сохраняет исходную иерархию.
- Совмещайте уровни в мировых координатах через **Добавлять**. В списках мешей, материалов, текстур и аудио можно выбрать ресурс и перейти к первому использующему его объекту.
- Режим **Риг · поза сцены** создаёт одну арматуру на общий скелет. Поза сцены становится исходной. Длина и ориентация костей восстанавливаются приблизительно. Неподдерживаемые меши экспортируются статически.

## [1.0.3](https://github.com/cxplay-1465/Unity-Scene-Exporter/releases/tag/v1.0.3)

### First public release · Version history

- **1.0.3** — GPL-3.0-only release, portable startup, bilingual documentation and a Windows CI template in docs/build.yml.
- **1.0.2** — Unity 6000.4 support, static batch extraction, external vertex streams and Unity 6 audio references.
- **1.0.1** — Fly and orbit controls, resizable Inspector, transparency sorting and baked poses for supported skinned meshes.
- **1.0.0** — Unity 2022.3 scene browsing, hierarchy, material inspection, audio preview and mesh or subtree export.

Skinned meshes are exported as static geometry. Original game shaders, editable rigs and animation are outside this release.

### История изменений

- **1.0.3** — первая публичная сборка под GPL-3.0-only. Портативный запуск, документация на двух языках и шаблон Windows CI в `docs/build.yml`.
- **1.0.2** — поддержка Unity 6000.4, извлечение мешей из статических батчей, внешние потоки вершин и ссылки на звук Unity 6.
- **1.0.1** — полёт и орбита, изменение ширины Inspector, сортировка прозрачности, запекание позы поддерживаемых моделей.
- **1.0.0** — просмотр сцен Unity 2022.3, иерархия, материалы, прослушивание аудио, экспорт меша или ветки.

В этой версии персонажи сохраняются как статические модели. Игровые шейдеры, редактируемый скелет и анимации не переносятся.
