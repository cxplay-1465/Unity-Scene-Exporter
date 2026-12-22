using System;
using System.IO;
using System.Linq;

namespace UnitySceneExporter;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--scan")
        {
            SceneData scene;
            try
            {
                scene = SceneData.Load(args[1],reportVersion:version=>{
                    if(!AssetFile.KnownLayout(version))
                        Console.Error.WriteLine($"Untested Unity version {version}. Loading may be incomplete.");
                });
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException
                or ArgumentException or NotSupportedException or OverflowException or IndexOutOfRangeException
                or System.Collections.Generic.KeyNotFoundException)
            {
                Console.Error.WriteLine($"Could not load {Path.GetFileName(args[1])}: {ex.Message}");
                Environment.ExitCode=1;
                return;
            }
            var nodes = scene.Roots.SelectMany(root => root.Walk()).ToArray();
            var materials = nodes.SelectMany(node => node.Materials).Distinct().ToArray();
            Console.WriteLine($"{scene.Version}: {nodes.Length} objects, {scene.Meshes} mesh instances, {nodes.Select(n=>n.Geometry).OfType<Geometry>().Distinct().Count()} distinct meshes, {scene.MeshErrors} unsupported, {materials.Length} materials, {nodes.Count(n=>n.Audio!=null)} audio clips");
            Console.WriteLine($"Audio sources {nodes.Count(n=>n.Components.Contains(82))}, preview {materials.Count(m=>m.Preview!=null)}");
            Console.WriteLine($"Lights: {Lamp.Collect(scene).Length} active / {nodes.Count(n=>n.Light!=null)} total");
            Console.WriteLine($"Alpha: {materials.Count(m=>m.Transparent)}");
            if (scene.MeshErrors > 0) Console.WriteLine(scene.FirstMeshError);
            return;
        }
        new System.Windows.Application().Run(new MainWindow(args.FirstOrDefault()));
    }
}
