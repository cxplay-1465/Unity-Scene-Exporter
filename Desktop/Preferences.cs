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
        Set("CanvasColor", "#10141B", "#EDF1F6");
        Set("PanelColor", "#191F29", "#FAFBFC");
        Set("BarColor", "#1B222E", "#DFE7F1");
        Set("FieldColor", "#10151D", "#FFFFFF");
        Set("Ink", "#E8EDF4", "#172438");
        Set("Secondary", "#B0C4DE", "#425574");
        Set("ControlColor", "#303B4C", "#D5E0F0");
        Set("Divider", "#43546D", "#A9BBD2");
    }
}
