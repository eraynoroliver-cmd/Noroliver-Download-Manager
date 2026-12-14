using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class IconMaker {
 static void Main(){
 int[] sizes={16,24,32,48,64,128,256};
 using(var stream=new BinaryWriter(File.Create("NDM.ico"))){
 stream.Write((short)0);stream.Write((short)1);stream.Write((short)sizes.Length);
 int offset=6+sizes.Length*16;
 foreach(int n in sizes){
 using(var b=new Bitmap(n,n))using(var g=Graphics.FromImage(b))using(var ms=new MemoryStream()){
 g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/256f,n/256f);
 var shape=new GraphicsPath();
 for(int i=0;i<4;i++)shape.AddArc(i==0||i==3?4:164,i<2?4:164,88,88,180+90*i,90);
 shape.CloseFigure();g.FillPath(new LinearGradientBrush(new Point(0,0),new Point(256,256),Color.FromArgb(92,248,207),Color.FromArgb(28,186,242)),shape);
 var ink=Color.FromArgb(8,24,45);
 var pen=new Pen(ink,15){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
 g.DrawLines(pen,new[]{new Point(92,62),new Point(128,96),new Point(164,62)});g.DrawLine(pen,128,32,128,90);
 g.DrawLines(pen,new[]{new Point(35,201),new Point(35,135),new Point(79,201),new Point(79,135)});
 var d=new GraphicsPath();d.AddLine(105,135,105,201);d.AddBezier(105,201,170,208,170,128,105,135);g.DrawPath(pen,d);
 g.DrawLines(pen,new[]{new Point(171,201),new Point(171,135),new Point(196,177),new Point(221,135),new Point(221,201)});
 if(n==16||n==48||n==128)b.Save("Chrome/"+n+".png",ImageFormat.Png);b.Save(ms,ImageFormat.Png);
 stream.Write((byte)n);stream.Write((byte)n);stream.Write((short)0);stream.Write((short)1);stream.Write((short)32);stream.Write((int)ms.Length);stream.Write(offset);
 var pos=stream.BaseStream.Position;stream.BaseStream.Position=offset;stream.Write(ms.ToArray());offset+=(int)ms.Length;stream.BaseStream.Position=pos;
 }
 }
 }
 }
}


