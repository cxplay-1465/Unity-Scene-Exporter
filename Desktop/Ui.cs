using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;

namespace UnitySceneExporter;

internal static class Ui
{
    internal static bool English, Hints;
    internal static void Apply(ResourceDictionary resources,Preferences prefs)
    {
        English=prefs.English;
        resources["LibraryHelp"]=English?"Select a resource to see its source and available actions. Double-click a prefab to open it in 3D.":"Выберите ресурс, чтобы увидеть исходный файл и доступные действия. Двойной щелчок по префабу откроет его в 3D.";
        resources["QueueHelp"]=English?"Choose a mesh or a branch with children. Each job keeps the options set when added.":"Добавьте меш или ветку с дочерними объектами. Для каждого задания сохранятся параметры на момент добавления.";
        resources["NavHome"]=English?"Home":"Главная";
        resources["NavScene"]=English?"Viewport":"Сцена";
        resources["NavAssets"]=English?"Scene assets":"Ресурсы сцены";
        resources["NavGlobal"]=English?"Game library":"Вся игра";
        resources["NavExport"]=English?"Export":"Экспорт";
        resources["OpenData"]=English?"Open game":"Открыть игру";
        resources["DrawerLabel"]=English?"Content Drawer    Ctrl+Space":"Ресурсы    Ctrl+Space";
        resources["OpenBrowser"]=English?"Full browser ↗":"Весь каталог ↗";
        resources["PickHint"]=English?"Select an object in the viewport or Outliner to inspect its properties.":"Выберите объект в сцене или в дереве выше, чтобы посмотреть его свойства.";
        resources["FrameLabel"]=English?"Frame · F":"Фокус · F";
        resources["RigOptions"]=English?"Rig and animation settings":"Риг и анимации";
        resources["DetailsTitle"]=English?"Details":"Свойства";
        resources["SearchHint"]=English?"Search    Ctrl+F":"Поиск    Ctrl+F";
        resources["DrawerHint"]=English?"Search · Double-click to locate":"Поиск · Двойной щелчок для перехода";
        resources["HomeHelp"]=English?"Scene assets lists the open levels. Game library includes prefabs, animations and other files from the game.":"«Ресурсы сцены» показывает содержимое открытых уровней. Во вкладке «Вся игра» можно найти префабы, анимации и другие ресурсы без загрузки сцены.";
        resources["EmptyHistory"]=English?"Opened games will appear here.":"Здесь появятся игры, которые вы открывали.";
        resources["Kind1"]=English?"Meshes":"Меши";
        resources["CopyTracksLabel"]=English?"Copy bindings":"Скопировать привязки";
        resources["DirectorLabel"]=English?"Cutscenes · Timeline":"Катсцены · Timeline";
        resources["FrontLabel"]=English?"Front":"Лицевая";
        resources["BackLabel"]=English?"Back":"Обратная";
        resources["FaceHint"]=English?"FaceOrientation shows front faces in blue and backs in red, even with culling on.":"FaceOrientation показывает лицевые стороны синим, обратные красным, даже при включённом отсечении.";
        resources["FlipLabel"]=English?"Flip normals":"Перевернуть нормали";
        resources["FlipHint"]=English?"Reverse all faces and normals in new export jobs.":"Изменить направление всех граней и нормалей в новых заданиях экспорта.";
        resources["StatsLabel"]=English?"Statistics":"Статистика";
        resources["UniqueLabel"]=English?"Unique meshes":"Уникальные";
        resources["InstancesLabel"]=English?"All instances":"Все экземпляры";
        resources["Kind2"]=English?"Materials":"Материалы";
        resources["Kind3"]=English?"Textures":"Текстуры";
        resources["Kind4"]=English?"Audio":"Аудио";
        resources["Kind5"]=English?"Lights":"Свет";
        resources["AllTracksLabel"]=English?"All tracks":"Все дорожки";
        resources["ShapesOnlyLabel"]=English?"Blend Shapes only":"Только Blend Shapes";
        resources["ShapesOnlyTip"]=English?"Preview and export matching shape weights. Keep the skeleton in its scene pose.":"Просмотр и экспорт совпавших весов форм. Скелет остаётся в позе сцены.";
        resources["RotationLabel"]=English?"Rotations only · keep bone lengths":"Только вращения · сохранить длину костей";
        resources["PreviewSizeLabel"]=English?"Scene texture previews · reload without Add to apply":"Текстуры сцены · переоткройте уровень без добавления";
        resources["PartialLabel"]=English?"Show potentially incompatible clips":"Показать потенциально несовместимые";
        resources["InspectorClipsLabel"]=English?"Animations":"Анимации";
        resources["WatchClip"]=English?"▶ Play in Scene":"▶ Воспроизвести в сцене";
        resources["SoloLabel"]=English?"Solo rig":"Только риг";
        resources["SoloTip"]=English?"Preview active skinned parts without shadow copies. Does not affect export.":"Показывать активные меши рига без теневых копий. На экспорт не влияет.";
        resources["BonesLabel"]=English?"Skeleton":"Скелет";
        resources["BackFrame"]=English?"Previous frame":"Предыдущий кадр";
        resources["NextFrame"]=English?"Next frame":"Следующий кадр";
        resources["EndMotionTip"]=English?"Restore scene pose":"Вернуть позу сцены";
        resources["RigFilter"]=English?"Find clips for the selected character":"Найти клипы выбранного персонажа";
        resources["GlobalOpen"]=English?"Browse game without a scene":"Открыть игру без сцены";
        resources["MapsLabel"]=English?"Material maps":"Карты материалов";
        resources["BakedLabel"]=English?"Baked lighting":"Запечённый свет";
        resources["FogLabel"]=English?"Fog distance · 0 off (Lit / Scene)":"Туман · 0 выкл. (Lit / Scene)";
        resources["MsaaLabel"]=English?"Anti-aliasing (MSAA)":"Сглаживание (MSAA)";
        resources["FilterLabel"]=English?"Anisotropic filtering":"Анизотропная фильтрация";
        resources["ShotTip"]=English?"Save viewport as PNG":"Сохранить вид в PNG";
        resources["AxisTip"]=English?"Click an axis to align the camera. Click again to reverse.":"Нажмите на ось для выравнивания камеры. Повторный клик меняет сторону.";
        resources["HullLabel"]=English?"UCX convex hull":"Выпуклая коллизия UCX";
        resources["DetachTip"]=English?"Open in a separate window":"Открыть в отдельном окне";
        resources["DockTip"]=English?"Dock in main window":"Вернуть в главное окно";
        Hints=prefs.NameHints;
        resources["UI0"]=English?"All types":"Все типы";
        resources["UI1"]=English?"Small tiles":"Мелкие плитки";
        resources["UI2"]=English?"Medium tiles":"Средние плитки";
        resources["UI3"]=English?"Large tiles":"Крупные плитки";
        resources["UI4"]=English?"Open _Data":"Открыть _Data";
        resources["UI5"]=English?"Settings · Ctrl+,":"Настройки · Ctrl+,";
        resources["UI6"]=English?"Settings":"Настройки";
        resources["UI7"]=English?"Game assets":"Ресурсы игры";
        resources["UI8"]=English?"Search by name or file":"Поиск по имени или файлу";
        resources["UI9"]=English?"Play":"Воспроизвести";
        resources["UI10"]=English?"Select the game’s _Data folder or resume a recent scene.":"Выберите папку игры с окончанием _Data или вернитесь к недавней сцене.";
        resources["UI11"]=English?"Open game    Ctrl+O":"Открыть игру    Ctrl+O";
        resources["UI12"]=English?"Recent games":"Недавние игры";
        resources["UI13"]=English?"Export":"Экспорт";
        resources["UI14"]=English?"Find in scene":"Найти в сцене";
        resources["UI15"]=English?"★ Favorites":"★ Избранное";
        resources["UI16"]=English?"Textures":"Текстуры";
        resources["UI17"]=English?"Lights":"Свет";
        resources["UI18"]=English?"+ Mesh":"+ Меш";
        resources["UI19"]=English?"+ Branch":"+ Ветка";
        resources["UI20"]=English?"Export folder…":"Папка экспорта…";
        resources["UI21"]=English?"Queue":"Очередь";
        resources["UI22"]=English?"Export queue":"Экспортировать очередь";
        resources["UI23"]=English?"Remove selected":"Убрать выбранное";
        resources["UI24"]=English?"Open folder":"Открыть папку";
        resources["UI25"]=English?"← Tiles   Esc":"← Плитки   Esc";
        resources["UI26"]=English?"Hide panels · Tab / Esc. Full screen · F11":"Скрыть панели · Tab / Esc. Полный экран · F11";
        resources["UI27"]=English?"Frame all":"Вся сцена";
        resources["UI28"]=English?"Fly":"Полёт";
        resources["UI29"]=English?"Switch between fly and orbit":"Переключить полёт и орбиту";
        resources["UI30"]=English?"Active only":"Только активные";
        resources["UI31"]=English?"Hide inactive GameObjects and their children":"Скрыть неактивные GameObject и их потомков в сцене";
        resources["UI32"]=English?"Keep open levels":"Добавить к сцене";
        resources["UI33"]=English?"Keep open scenes in world coordinates":"Оставлять уже открытые сцены в мировых координатах";
        resources["UI34"]=English?"Bookmarks":"Закладки";
        resources["UI35"]=English?"Bookmark name (optional)":"Название закладки (необязательно)";
        resources["UI36"]=English?"+ Camera":"+ Камера";
        resources["UI37"]=English?"+ Object":"+ Объект";
        resources["UI38"]=English?"Go to":"Перейти";
        resources["UI39"]=English?"Delete":"Удалить";
        resources["UI40"]=English?"Largest first":"Сначала крупные";
        resources["UI41"]=English?"+ Queue selected meshes":"+ Выбранные меши в очередь";
        resources["UI42"]=English?"Ctrl or Shift to select multiple items":"Ctrl или Shift для множественного выбора";
        resources["UI43"]=English?"★  Favorites":"★  Избранное";
        resources["UI44"]=English?"Search by name or AudioSource":"Поиск по имени или AudioSource";
        resources["UI45"]=English?"Go to instance":"Перейти к экземпляру";
        resources["UI46"]=English?"Hide":"Скрыть";
        resources["UI47"]=English?"H · hide or show branch":"H · скрыть или показать ветку";
        resources["UI48"]=English?"Isolate":"Изоляция";
        resources["UI49"]=English?"All":"Все";
        resources["UI50"]=English?"Frame   ·   F":"В фокус   ·   F";
        resources["UI51"]=English?"Export rig":"Экспортировать риг";
        resources["BindLabel"]=English?"Bind Pose as rest pose":"Исходная поза · Bind Pose";
        resources["BindTip"]=English?"Uncheck to use the scene pose as rest pose":"Снимите флажок для использования позы сцены как исходной";
        resources["ClipsLabel"]=English?"AnimationClips + Scene Pose":"Анимации + поза сцены";
        resources["UI52"]=English?"Build armatures for supported meshes":"Создать арматуру для каждого поддерживаемого меша";
        resources["ActionLabel"]=English?"Export button in Details":"Кнопка экспорта в свойствах";
        resources["QuickQueue"]=English?"Quick add to queue":"Быстрое добавление в очередь";
        resources["QuickExport"]=English?"Quick export":"Быстрый экспорт";
        resources["ExportMenu"]=English?"Open export queue":"Переход к меню очереди экспорта";
        resources["UI53"]=prefs.ExportAction switch {
            InspectorAction.Queue=>English?"Add to queue":"Добавить в очередь",
            InspectorAction.Export=>English?"Export now":"Экспортировать сейчас",
            _=>English?"Export…":"Экспорт…" };
        resources["UI54"]=English?"Exposure":"Экспозиция";
        resources["UI55"]=English?"RMB look   ·   WASD fly   ·   Q/E height   ·   Shift boost   ·   Wheel speed":"ПКМ  обзор   ·   WASD  полёт   ·   Q/E  высота   ·   Shift  быстрее   ·   Колесо  скорость";
        resources["UI56"]=English?"Preview   ↵":"Просмотр   ↵";
        resources["UI57"]=English?"Dark":"Тёмная";
        resources["UI58"]=English?"Light":"Светлая";
        resources["UI59"]=English?"Interface and viewport":"Интерфейс и просмотр";
        resources["UI60"]=English?"Interface language":"Язык интерфейса";
        resources["UI61"]=English?"Russian hints for object and asset names":"Подсказки на русском для имён объектов и ресурсов";
        resources["UI62"]=English?"Theme":"Тема";
        resources["UI63"]=English?"Backface culling":"Скрывать обратные стороны граней (Backface Culling)";
        resources["UI64"]=English?"Disable for two-sided materials, foliage and thin walls.":"Отключите для двусторонних материалов, листвы и тонких стен.";
        resources["UI65"]=English?"Field of view":"Угол обзора";
        resources["UI66"]=English?"Export folder":"Папка экспорта";
        resources["UI67"]=English?"Browse…":"Выбрать…";
        resources["UI68"]=English?"Leave blank to use Exported beside the application. Game and Meshes folders are created inside.":"Пустое поле — Exported рядом с программой. Внутри создаются папки игры и Meshes.";
        resources["UI69"]=English?"Leave blank to detect Blender automatically.":"Пустое поле — автоматический поиск Blender.";
        resources["UI70"]=English?"Reset":"Сбросить";
        resources["UI71"]=English?"Save":"Сохранить";
        resources["UI72"]=English?"Cancel":"Отмена";
    }

    static readonly Lazy<Dictionary<string,string>> words=new(()=>ReadWords(Path.Combine(AppContext.BaseDirectory,"names.ru.txt")));
    internal static Dictionary<string,string> ReadWords(string file)
    {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach(var line in File.ReadLines(file))
            {
                if(line.StartsWith('#')) continue;
                int split=line.IndexOf('=');
                if(split<=0) continue;
                var key=line[..split].Trim();
                var value=line[(split+1)..].Trim();
                if(key.Length>0 && value.Length>0) result[key]=value;
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
        return result;
    }
    static readonly Regex token=new(@"[A-Z]+(?![a-z])|[A-Z]?[a-z]+",RegexOptions.Compiled);
    // Only the UI thread requests hints. Avoid tokenizing the same names on every keystroke.
    static readonly Dictionary<string,(string Display,string Words)> cache=new(StringComparer.Ordinal);
    internal static void ClearHints()=>cache.Clear();
    internal static string Hint(string name)
    {
        if(!Hints) return "";
        if(cache.TryGetValue(name,out var cached)) return cached.Display;
        if(cache.Count>=100000) cache.Clear();
        var matches=token.Matches(name);
        var parts=new List<string>();
        var singles=new List<string>();
        bool consumed=false;
        for(int i=0;i<matches.Count;i++)
        {
            string key=matches[i].Value;
            words.Value.TryGetValue(key,out var translation);
            if(translation!=null) singles.Add(translation);
            if(consumed) { consumed=false; continue; }
            if(i+1<matches.Count && words.Value.TryGetValue(key+" "+matches[i+1].Value,out var phrase))
            {
                parts.Add(phrase);
                consumed=true;
            }
            else if(translation!=null) parts.Add(translation);
        }
        var result=string.Join(" ",parts);
        cache[name]=(result,string.Join(" ",singles));
        return result;
    }
    internal static string Display(string name)
    {
        string hint=Hint(name);
        return hint==""?name:name+"  ·  "+hint;
    }
    internal static bool MatchName(string name,string query)=>
        name.Contains(query,StringComparison.OrdinalIgnoreCase) ||
        (Hints && (Hint(name).Contains(query,StringComparison.OrdinalIgnoreCase) || cache[name].Words.Contains(query,StringComparison.OrdinalIgnoreCase)));
}
