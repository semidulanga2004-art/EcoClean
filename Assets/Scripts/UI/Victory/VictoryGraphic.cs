using UnityEngine;
using UnityEngine.UI;

namespace EcoClean.Victory
{
    // Procedural shapes keep the award and button edges crisp at different canvas scales.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class VictoryGraphic : MaskableGraphic
    {
        public enum Style { Board, Award, Replay, Menu, Track }
        public Style style;

        private static Color32 Ink(uint hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float w = rectTransform.rect.width, h = rectTransform.rect.height;
            void Box(float x, float y, float width, float height, float r, uint bottom, uint top)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(new Vector2(x,y), Color.Lerp(Ink(bottom), Ink(top), .5f), Vector2.zero);
                for (int corner = 0; corner < 4; corner++)
                {
                    float cx = x + (corner == 0 || corner == 3 ? 1 : -1) * (width/2-r);
                    float cy = y + (corner < 2 ? 1 : -1) * (height/2-r);
                    for (int j = 0; j <= 12; j++)
                    {
                        float a = (corner + j/12f) * Mathf.PI/2;
                        var p = new Vector2(cx+r*Mathf.Cos(a), cy+r*Mathf.Sin(a));
                        mesh.AddVert(p, Color.Lerp(Ink(bottom), Ink(top), .5f+(p.y-y)/height), Vector2.zero);
                        int n = mesh.currentVertCount-1;
                        if (n > first+1) mesh.AddTriangle(first,n,n-1);
                    }
                }
                mesh.AddTriangle(first,first+1,mesh.currentVertCount-1);
            }
            void Star(float x, float y, float radius)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(new Vector2(x,y), Ink(0xffdf58), Vector2.zero);
                for (int j=0; j<=10; j++)
                {
                    float a = j*Mathf.PI/5;
                    var p = new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius*(j%2==0 ? 1 : .48f);
                    mesh.AddVert(new Vector2(x,y)+p, Ink(p.y>0 ? 0xfff5abu : 0xffae27u),Vector2.zero);
                    if (j>0) mesh.AddTriangle(first,first+j,first+j+1);
                }
            }
            switch (style)
            {
                case Style.Board:
                    Box(0,-10,w+10,h+10,70,0x032f2c,0x032f2c);
                    Box(0,0,w,h,66,0xeaba55,0xfff4bd);
                    Box(0,0,w-12,h-12,60,0x053b34,0x0a6450);
                    Box(0,25,w-114,248,38,0x06382f,0x04352f);
                    Box(0,-220,w-122,2,1,0x377765,0x377765);
                    Star(-217,17,22);
                    Star(217,17,22);
                    break;
                case Style.Award:
                    Box(0,-5,161,161,80,0x032f2c,0x032f2c);
                    Box(0,0,156,156,78,0xe58d17,0xfff9ae);
                    Box(0,0,138,138,69,0xffce33,0xf99513);
                    Box(0,0,126,126,63,0x09805a,0x064438);
                    Star(0,2,54);
                    foreach (int side in new[]{-1,1})
                    {
                        Star(side*115,6,23);
                        Star(side*164,-12,12);
                    }
                    break;
                case Style.Track:
                    Box(0,0,w,h,h/2,0x012e28,0x012e28);
                    break;
                default:
                    bool play = style == Style.Replay;
                    Box(0,-7,w,h,h/2,0x022e26,0x022e26);
                    Box(0,0,w,h,h/2,play ? 0xffad25u : 0x72caa2u,0xfff4c8);
                    Box(0,0,w-8,h-8,h/2-4,play ? 0xffb72cu : 0x076249u,play ? 0xffe884u : 0x11966bu);
                    break;
            }
        }
    }
}
