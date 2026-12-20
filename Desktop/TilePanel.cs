using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace UnitySceneExporter;

// Fixed grid with pixel scrolling. Only visible rows own WPF controls.
public sealed class TilePanel : VirtualizingPanel, IScrollInfo
{
    int columns=1, first;
    double width=166,height=182;
    public ScrollViewer? ScrollOwner { get; set; }
    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public double ExtentWidth=>ViewportWidth;
    public double ExtentHeight {get;private set;}
    public double ViewportWidth {get;private set;}
    public double ViewportHeight {get;private set;}
    public double HorizontalOffset=>0;
    public double VerticalOffset {get;private set;}

    protected override Size MeasureOverride(Size size)
    {
        var owner=ItemsControl.GetItemsOwner(this);
        if(owner==null) return default;
        width=(double)FindResource("TileWidth");
        height=(double)FindResource("TileHeight");
        ViewportWidth=double.IsFinite(size.Width)?size.Width:width;
        ViewportHeight=double.IsFinite(size.Height)?size.Height:height;
        int count=owner.Items.Count;
        int anchor=(int)(VerticalOffset/height)*columns;
        int next=Math.Max(1,(int)(ViewportWidth/width));
        if(next!=columns) VerticalOffset=anchor/next*height;
        columns=next;
        ExtentHeight=((count+columns-1)/columns)*height;
        VerticalOffset=Math.Clamp(VerticalOffset,0,Math.Max(0,ExtentHeight-ViewportHeight));
        ScrollOwner?.InvalidateScrollInfo();
        first=Math.Max(0,(int)(VerticalOffset/height)-1)*columns;
        int last=Math.Min(count,((int)Math.Ceiling((VerticalOffset+ViewportHeight)/height)+1)*columns);
        var children=InternalChildren;
        var generator=ItemContainerGenerator;
        for(int i=children.Count-1;i>=0;i--)
        {
            var position=new GeneratorPosition(i,0);
            int index=generator.IndexFromGeneratorPosition(position);
            if(index>=first && index<last) continue;
            generator.Remove(position,1);
            RemoveInternalChildRange(i,1);
        }
        if(first<last)
        {
            using var scope=generator.StartAt(generator.GeneratorPositionFromIndex(first),GeneratorDirection.Forward,true);
            for(int index=first;index<last;index++)
            {
                var item=(UIElement)generator.GenerateNext(out bool created);
                if(created)
                {
                    if(index-first==children.Count) AddInternalChild(item);
                    else InsertInternalChild(index-first,item);
                    generator.PrepareItemContainer(item);
                }
                item.Measure(new Size(width,height));
            }
        }
        return new Size(ViewportWidth,ViewportHeight);
    }

    protected override Size ArrangeOverride(Size size)
    {
        for(int i=0;i<InternalChildren.Count;i++)
        {
            int k=first+i;
            InternalChildren[i].Arrange(new Rect(k%columns*width,k/columns*height-VerticalOffset,width,height));
        }
        return size;
    }

    protected override void OnItemsChanged(object sender,ItemsChangedEventArgs args)
    {
        base.OnItemsChanged(sender,args);
        if(args.Action==System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            VerticalOffset=0;
        InvalidateMeasure();
    }
    public void SetVerticalOffset(double value)
    {
        double y=Math.Clamp(value,0,Math.Max(0,ExtentHeight-ViewportHeight));
        if(y==VerticalOffset) return;
        VerticalOffset=y;
        ScrollOwner?.InvalidateScrollInfo();
        InvalidateMeasure();
    }
    protected override void BringIndexIntoView(int index)
    {
        double y=index/columns*height;
        if(y<VerticalOffset) SetVerticalOffset(y);
        else if(y+height>VerticalOffset+ViewportHeight) SetVerticalOffset(y+height-ViewportHeight);
    }
    public Rect MakeVisible(Visual visual,Rect rectangle)
    {
        var owner=ItemsControl.GetItemsOwner(this);
        if(ItemsControl.ContainerFromElement(owner,visual) is DependencyObject item)
        {
            int index=owner.ItemContainerGenerator.IndexFromContainer(item);
            if(index>=0) BringIndexIntoView(index);
        }
        return rectangle;
    }
    public void LineUp()=>SetVerticalOffset(VerticalOffset-height/3);
    public void LineDown()=>SetVerticalOffset(VerticalOffset+height/3);
    public void PageUp()=>SetVerticalOffset(VerticalOffset-ViewportHeight);
    public void PageDown()=>SetVerticalOffset(VerticalOffset+ViewportHeight);
    public void MouseWheelDown()=>SetVerticalOffset(VerticalOffset+height);
    public void MouseWheelUp()=>SetVerticalOffset(VerticalOffset-height);
    public void SetHorizontalOffset(double value) {}
    public void LineLeft() {}
    public void LineRight() {}
    public void MouseWheelLeft() {}
    public void MouseWheelRight() {}
    public void PageLeft() {}
    public void PageRight() {}
}
