using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace UnitySceneExporter;

public partial class MainWindow
{
    (string Label,string Value)[] SceneNumbers(Node? scope)
    {
        var roots=levelInfo.Keys.Where(n=>scope==null || n==scope).ToArray();
        var nodes=roots.SelectMany(r=>r.Children).SelectMany(n=>n.Walk()).ToArray();
        var instances=nodes.Where(n=>n.Geometry!=null).ToArray();
        var meshes=instances.Select(n=>n.Geometry!).Distinct().ToArray();
        var materials=nodes.SelectMany(n=>n.Materials).Distinct().ToArray();
        string T(string en,string ru)=>Ui.English?en:ru;
        string Pair(long a,long b)=>$"{a:N0}   /   {b:N0}";
        return [
            (T("Levels","Уровни"),roots.Length.ToString("N0")),
            ("GameObjects",nodes.Length.ToString("N0")),
            (T("Unique meshes","Уникальные меши"),meshes.Length.ToString("N0")),
            (T("Mesh instances","Экземпляры мешей"),instances.Length.ToString("N0")),
            (T("Vertices","Вершины"),Pair(meshes.Sum(g=>g.Vertices.LongLength),instances.Sum(n=>n.Geometry!.Vertices.LongLength))),
            (T("Triangles","Треугольники"),Pair(meshes.Sum(g=>g.Parts.Sum(p=>p.LongLength/3)),
                instances.Sum(n=>Exporter.Parts(n).Sum(i=>n.Geometry!.Parts[i].LongLength/3)))),
            (T("Materials","Материалы"),materials.Length.ToString("N0")),
            (T("Material textures","Текстуры материалов"),materials.SelectMany(m=>m.Maps).Select(m=>(m.Path,m.Start)).Distinct().Count().ToString("N0")),
            (T("Audio clips","Аудиоклипы"),nodes.Select(n=>n.Audio).OfType<Clip>().Distinct().Count().ToString("N0")),
            (T("Lights","Источники света"),nodes.Count(n=>n.Light!=null).ToString("N0")),
            (T("Mesh load errors","Ошибки загрузки мешей"),roots.Sum(r=>levelInfo[r].Errors).ToString("N0"))
        ];
    }

    void ShowStats(object sender,RoutedEventArgs e)
    {
        if(levelInfo.Count==0 || !Scenes.IsEnabled) return;
        bool en=Ui.English;
        var dialog=new Window {Owner=this,Title=en?"Scene statistics":"Статистика сцены",
            Width=530,Height=580,MinWidth=405,MinHeight=310,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily};
        dialog.Resources.MergedDictionaries.Add(Resources);
        dialog.SetResourceReference(BackgroundProperty,"PanelColor");
        dialog.SetResourceReference(ForegroundProperty,"Ink");
        var panel=new DockPanel {Margin=new Thickness(16)};
        dialog.Content=panel;
        var roots=levelInfo.Keys.ToArray();
        var levels=new ComboBox {Padding=new Thickness(7),Margin=new Thickness(0,0,0,12)};
        levels.Items.Add(en?"All loaded levels":"Все загруженные уровни");
        foreach(var root in roots) levels.Items.Add(root.Name);
        DockPanel.SetDock(levels,Dock.Top);
        panel.Children.Add(levels);
        var copy=new Button {Content=en?"Copy report":"Скопировать отчёт",Padding=new Thickness(12,6,12,6)};
        DockPanel.SetDock(copy,Dock.Bottom);
        panel.Children.Add(copy);
        var table=new StackPanel();
        panel.Children.Add(new ScrollViewer {Content=table,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        string report="";
        copy.Click+=(_,_)=>Copy(report);
        levels.SelectionChanged+=(_,_)=>{
            if(levels.SelectedIndex<0) return;
            var rows=SceneNumbers(levels.SelectedIndex==0?null:roots[levels.SelectedIndex-1]);
            table.Children.Clear();
            foreach(var row in rows)
            {
                var line=new DockPanel {Margin=new Thickness(2,6,2,6)};
                var value=new TextBlock {Text=row.Value,FontWeight=FontWeights.SemiBold};
                DockPanel.SetDock(value,Dock.Right);
                line.Children.Add(value);
                line.Children.Add(new TextBlock {Text=row.Label,TextWrapping=TextWrapping.Wrap});
                table.Children.Add(line);
            }
            string note=en?"Vertices and triangles show unique meshes / all instances. Includes hidden and inactive objects."
                :"Вершины и треугольники указаны для уникальных мешей / всех экземпляров. Учтены скрытые и неактивные объекты.";
            table.Children.Add(new TextBlock {Text=note,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,10,2,12),Opacity=0.8});
            report=levels.SelectedItem+"\n"+string.Join("\n",rows.Select(r=>r.Label+"\t"+r.Value))+"\n"+note;
        };
        levels.SelectedIndex=0;
        dialog.ShowDialog();
    }
}
