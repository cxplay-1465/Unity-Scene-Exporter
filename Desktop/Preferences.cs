using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace UnitySceneExporter;

internal enum InspectorAction { Queue, Export, Menu }

internal sealed record Preferences
{
    public InspectorAction ExportAction { get; init; } = InspectorAction.Menu;
    public bool English { get; init; }
    public bool ExportRig { get; init; }
    public bool BindPose { get; init; } = true;
    public bool ExportAnimations { get; init; } = true;
    public bool NameHints { get; init; }
    public bool LightTheme { get; init; }
    public double FogDistance {get;init;}
    public int Samples { get; init; }
    public int PreviewSize { get; init; } = 1024;
    public int Anisotropy { get; init; } = 4;
    public bool CullBackFaces { get; init; }
    public string ExportRoot { get; init; } = "";
    public string BlenderPath { get; init; } = "";
    public double FieldOfView { get; init; } = 65;
    public string Output => string.IsNullOrWhiteSpace(ExportRoot)
        ? Path.Combine(AppContext.BaseDirectory, "Exported") : ExportRoot;

    static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UnitySceneExporter", "settings.json");

    public static Preferences Load()
    {
        try
        {
            var value = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName));
            if (value != null && value.FieldOfView is >= 35 and <= 110 &&
                (string.IsNullOrWhiteSpace(value.ExportRoot) || Path.IsPathFullyQualified(value.ExportRoot)))
                return value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new Preferences();
    }

    public void Save()
    {
        string path = FileName;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    public void ApplyTheme(FrameworkElement window)
    {
        void Set(string key, string dark, string light)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(LightTheme ? light : dark));
            brush.Freeze();
            window.Resources[key] = brush;
        }
        Set("CanvasColor", "#151515", "#EDF1F6");
        Set("PanelColor", "#252525", "#FAFBFC");
        Set("BarColor", "#191919", "#DFE7F1");
        Set("FieldColor", "#141414", "#FFFFFF");
        Set("Ink", "#EEEEEE", "#172438");
        Set("Secondary", "#B8B8B8", "#425574");
        Set("ControlColor", "#393939", "#D5E0F0");
        Set("Divider", "#484848", "#A9BBD2");
    }
}
