using UnityEngine;
using UnityEngine.UI;

// Vector artwork scales with the menu Canvas and uses the normal Button tint transitions.
[ExecuteAlways]
public sealed class ParkMenuGraphic : MaskableGraphic
{
    public enum Design { Play, Guide, Exit, Back, Panel, Station, Organic, Paper, Plastic }
    [SerializeField] private Design design;

    public void SetDesign(Design value)
    {
        design = value;
        SetVerticesDirty();
    }

    private static Color32 Paint(uint rgb, byte alpha = 255) =>
        new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);

    private static void Box(VertexHelper mesh, float x, float y, float w, float h,
        float radius, Color32 bottom, Color32? top = null)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(new Vector2(x,y), Color32.Lerp(bottom,top ?? bottom,.5f), Vector2.zero);
        const int steps = 10;
        for (int corner = 0; corner < 4; corner++)
        {
            float cx = x + (corner == 0 || corner == 3 ? 1 : -1) * (w/2-radius);
            float cy = y + (corner < 2 ? 1 : -1) * (h/2-radius);
            for (int i = 0; i <= steps; i++)
            {
                float angle = (corner + (float)i/steps) * Mathf.PI/2;
                var p = new Vector2(cx + radius*Mathf.Cos(angle), cy + radius*Mathf.Sin(angle));
                mesh.AddVert(p, Color32.Lerp(bottom,top ?? bottom,(p.y-y)/h+.5f), Vector2.zero);
                int n = mesh.currentVertCount - 1;
                if (n > start+1) mesh.AddTriangle(start,n,n-1);
            }
        }
        mesh.AddTriangle(start,start+1,mesh.currentVertCount-1);
    }

    private static void Triangle(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Color32 color)
    {
        int i = mesh.currentVertCount;
        mesh.AddVert(a,color,Vector2.zero);
        mesh.AddVert(b,color,Vector2.zero);
        mesh.AddVert(c,color,Vector2.zero);
        mesh.AddTriangle(i,i+1,i+2);
    }

    private static void Leaf(VertexHelper mesh, Vector2 basePoint, Vector2 direction)
    {
        var side = new Vector2(-direction.y,direction.x)*.31f;
        var middle = basePoint + direction*.48f;
        Triangle(mesh,basePoint,middle+side,basePoint+direction,Paint(0xBCDB56));
        Triangle(mesh,basePoint,basePoint+direction,middle-side,Paint(0x79B94C));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        var ink = Paint(0x073F38);
        var cream = Paint(0xFFF8DA);
        if (design >= Design.Station)
        {
            bool header = design == Design.Station;
            Box(mesh,0,0,rect.width,rect.height,12,ink);
            Box(mesh,0,0,rect.width-5,rect.height-5,10,header ? Paint(0xFFD678) : cream);
            uint face = design == Design.Organic ? 0x08724Bu : design == Design.Paper ? 0xFFCE44u :
                design == Design.Plastic ? 0x1656AEu : 0x094A40u;
            Box(mesh,0,0,rect.width-10,rect.height-10,8,Paint(face));
            if (header)
            {
                foreach (int side in new[]{-1,1})
                {
                    var stem = new Vector2(245*side,-9);
                    Leaf(mesh,stem,new Vector2(44*side,12));
                    Leaf(mesh,stem,new Vector2(17*side,28));
                }
            }
            return;
        }
        if (design == Design.Panel)
        {
            Box(mesh,0,0,rect.width,rect.height,0,Paint(0x022F30,162));
            Box(mesh,0,-13,940,698,58,Paint(0x001E23,110));
            Box(mesh,0,0,936,690,56,ink);
            Box(mesh,0,0,922,676,50,Paint(0xFFD472));
            Box(mesh,0,0,912,666,45,Paint(0xFFF2CE),Paint(0xFFFEF2));
            Box(mesh,0,260,900,134,41,ink,Paint(0x116452));
            for (int sign=-1; sign<=1; sign+=2)
            {
                var stem = new Vector2(sign*256,244);
                Leaf(mesh,stem,new Vector2(sign*88,22));
                Leaf(mesh,stem,new Vector2(sign*34,51));
                Leaf(mesh,stem,new Vector2(sign*63,-19));
            }
            Box(mesh,0,-90,766,3,1,Paint(0xDFD8AC));
            return;
        }

        float w = rect.width, h = rect.height, r = h*.42f;
        bool play = design == Design.Play;
        Box(mesh,0,-9,w+4,h+4,r,Paint(0x052B29,110));
        Box(mesh,0,-4,w,h,r,ink);
        Box(mesh,0,2,w-6,h-5,r-3,cream);
        Box(mesh,0,2,w-14,h-13,r-6,play ? Paint(0xEE9617) : ink);
        Box(mesh,0,5,w-16,h-20,r-8,play ? Paint(0xFFBB31) : Paint(0x07574A),
            play ? Paint(0xFFE985) : Paint(0x159070));
        float x = -w/2 + h*.55f;
        Color32 icon = play ? ink : cream;
        if (play)
            Triangle(mesh,new Vector2(x-10,-16),new Vector2(x-10,26),new Vector2(x+23,5),icon);
        else if (design == Design.Guide)
        {
            Box(mesh,x,5,40,40,20,icon);
            Box(mesh,x,14,6,6,3,ink);
            Box(mesh,x,0,6,15,3,ink);
        }
        else
        {
            int dir = design == Design.Back ? -1 : 1;
            Box(mesh,x,5,29,6,3,icon);
            Triangle(mesh,new Vector2(x+dir*4,20),new Vector2(x+dir*21,5),new Vector2(x+dir*4,-10),icon);
            if (design == Design.Exit) Box(mesh,x-18,5,5,35,2,icon);
        }
    }
}
