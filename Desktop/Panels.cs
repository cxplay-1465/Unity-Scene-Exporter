using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace UnitySceneExporter;

public partial class MainWindow
{
    readonly Dictionary<Border,Window> floating=new();
    readonly Dictionary<Border,Rect> panelBounds=new();

    void TogglePanel(object sender,RoutedEventArgs e)
    {
        bool left=sender==SideToggle;
        Border slot=left?Sidebar:Inspector;
        if(floating.TryGetValue(slot,out var current)) { current.Close(); return; }

        var button=(Button)sender;
        var panel=slot.Child;
        var window=new Window {
            Owner=this,ShowInTaskbar=false,ShowActivated=false,
            Width=Math.Max(slot.ActualWidth+20,left?300:380),
            Height=Math.Max(440,slot.ActualHeight),
            MinWidth=left?230:280,MinHeight=400,
            WindowStartupLocation=WindowStartupLocation.Manual,
            FontFamily=FontFamily,FontSize=FontSize
        };
        var point=PointToScreen(new Point(left?12:Math.Max(0,ActualWidth-window.Width-12),64));
        var origin=PresentationSource.FromVisual(this)!.CompositionTarget.TransformFromDevice.Transform(point);
        window.Left=origin.X;
        window.Top=origin.Y;
        if(panelBounds.TryGetValue(slot,out var rect))
        {
            window.Left=rect.X; window.Top=rect.Y;
            window.Width=rect.Width; window.Height=rect.Height;
        }
        window.Resources.MergedDictionaries.Add(Resources);
        window.SetResourceReference(BackgroundProperty,"PanelColor");
        window.SetResourceReference(ForegroundProperty,"Ink");
        var holder=new Border {Padding=slot.Padding};
        window.Content=holder;
        window.PreviewKeyDown+=(_,key)=>{
            if(Keyboard.FocusedElement is TextBox) return;
            if(key.Key==Key.F && Keyboard.Modifiers==ModifierKeys.None && selected!=null)
            {
                Frame(selected.Walk());
                key.Handled=true;
            }
            else key.Handled=Shortcut(key.Key==Key.System?key.SystemKey:key.Key);
        };
        window.Closing+=(_,_)=>{
            var bounds=window.RestoreBounds;
            if(!bounds.IsEmpty && double.IsFinite(bounds.X) && double.IsFinite(bounds.Y))
                panelBounds[slot]=bounds;
        };
        window.Closed+=(_,_)=>{
            floating.Remove(slot);
            if(!IsLoaded || !IsVisible) return;
            holder.Child=null;
            slot.Child=panel;
            button.Content="↗";
            button.SetResourceReference(ToolTipProperty,"DetachTip");
            SyncPanels();
        };
        slot.Child=null;
        holder.Child=panel;
        floating.Add(slot,window);
        button.Content="↙";
        button.SetResourceReference(ToolTipProperty,"DockTip");
        SyncPanels();
    }

    void SyncPanels()
    {
        SideLabel.Text=page=="Assets"?"Assets":"Hierarchy";
        bool show=!compact && (page is "Scene" or "Assets");
        foreach(var slot in new[]{Sidebar,Inspector})
        {
            bool left=slot==Sidebar;
            var grip=left?LeftGrip:RightGrip;
            bool detached=floating.TryGetValue(slot,out var w);
            slot.Visibility=grip.Visibility=detached || compact?Visibility.Collapsed:Visibility.Visible;
            if(w==null) continue;
            w.Title=(left?SideLabel.Text:"Inspector")+" · Unity Scene Exporter";
            if(show && !w.IsVisible) w.Show();
            else if(!show && w.IsVisible) w.Hide();
        }
    }
}
