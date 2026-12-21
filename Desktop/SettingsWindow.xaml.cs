using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace UnitySceneExporter;

internal partial class SettingsWindow : UserControl
{
    internal event Action<Preferences?>? Done;
    void Cancel(object sender,RoutedEventArgs e)=>Done?.Invoke(null);
    internal Preferences Result { get; private set; }

    internal SettingsWindow(Preferences current)
    {
        Result = current;
        InitializeComponent();
        Populate(current);
    }

    void Populate(Preferences settings)
    {
        UiLanguage.SelectedIndex=settings.English?1:0;
        NameHints.IsChecked=settings.NameHints;
        Theme.SelectedIndex = settings.LightTheme ? 1 : 0;
        Msaa.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{0,2,4,8},settings.Samples));
        FilterQuality.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{1,2,4,8,16},settings.Anisotropy));
        Cull.IsChecked = settings.CullBackFaces;
        PreviewSize.SelectedIndex=settings.PreviewSize switch {256=>2,512=>1,_=>0};
        Folder.Text = settings.ExportRoot;
        ActionChoice.SelectedIndex=Enum.IsDefined(settings.ExportAction)?(int)settings.ExportAction:2;
        Blender.Text = settings.BlenderPath;
        Fog.Value=settings.FogDistance;
        Fov.Value = settings.FieldOfView;
        Error.Text = "";
    }

    void PreviewTheme(object sender, SelectionChangedEventArgs e) =>
        (Result with { LightTheme = Theme.SelectedIndex == 1 }).ApplyTheme(this);

    void Reset(object sender, RoutedEventArgs e) => Populate(new Preferences());

    void BrowseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = (Ui.English?"Export folder":"Папка экспорта") };
        if (Directory.Exists(Folder.Text)) dialog.InitialDirectory = Folder.Text;
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) Folder.Text = dialog.FolderName;
    }

    void BrowseBlender(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Blender|blender.exe" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) Blender.Text = dialog.FileName;
    }

    void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            var result = new Preferences {
                ExportRig=Result.ExportRig, BindPose=Result.BindPose, ExportAnimations=Result.ExportAnimations,
                English=UiLanguage.SelectedIndex==1,
                NameHints=NameHints.IsChecked==true,
                LightTheme = Theme.SelectedIndex == 1,
                FogDistance=Fog.Value,
                Samples=new[]{0,2,4,8}[Msaa.SelectedIndex],
                Anisotropy=new[]{1,2,4,8,16}[FilterQuality.SelectedIndex],
                CullBackFaces = Cull.IsChecked == true,
                PreviewSize=new[]{1024,512,256}[PreviewSize.SelectedIndex],
                ExportRoot = Folder.Text.Trim(),
                ExportAction=(InspectorAction)ActionChoice.SelectedIndex,
                BlenderPath = Blender.Text.Trim(),
                FieldOfView = Fov.Value
            };
            if (!Path.IsPathFullyQualified(result.Output) || File.Exists(result.Output))
                throw new IOException((Ui.English?"Enter an absolute export folder path.":"Укажите полный путь к папке экспорта."));
            if (result.BlenderPath.Length > 0 && (!File.Exists(result.BlenderPath) ||
                !Path.GetFileName(result.BlenderPath).Equals("blender.exe", StringComparison.OrdinalIgnoreCase)))
                throw new IOException((Ui.English?"Select an existing blender.exe.":"Выберите существующий blender.exe."));
            if (result.ExportRoot.Length > 0) Directory.CreateDirectory(result.Output);
            result.Save();
            Result = result;
            Done?.Invoke(result);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Error.Text = ex.Message;
        }
    }
}
