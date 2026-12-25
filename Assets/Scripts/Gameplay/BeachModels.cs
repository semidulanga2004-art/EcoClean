using System;
using System.Collections.Generic;
using UnityEngine;

// Bake each design once, sharing one flat-colour atlas across the whole beach.
public sealed class BeachModels : MonoBehaviour
{
    private readonly Dictionary<string,Mesh> meshes = new();
    private readonly Dictionary<int,Vector2> palette = new();
    private readonly List<Vector3> vertices = new();
    private readonly List<Vector2> uv = new();
    private readonly List<int> triangles = new();
    private Texture2D atlas;
    private Material paint;
    private Vector2 colour;
    private bool dirty;

    private void Awake()
    {
        atlas = new Texture2D(16,16,TextureFormat.RGBA32,false) { filterMode = FilterMode.Point };
        paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        paint.SetTexture("_BaseMap",atlas);
        paint.SetFloat("_Smoothness",.24f);
    }

    private void LateUpdate()
    {
        if (!dirty) return;
        atlas.Apply();
        dirty = false;
    }

    internal Transform Model(Transform parent,string key,Vector3 pos,Action<BeachModels> build)
    {
        if (!meshes.TryGetValue(key,out var mesh))
        {
            vertices.Clear();
            triangles.Clear();
            uv.Clear();
            build(this);
            mesh = new Mesh { name = key };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            meshes.Add(key,mesh);
        }
        var obj = new GameObject(key,typeof(MeshFilter),typeof(MeshRenderer));
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition = pos;
        obj.GetComponent<MeshFilter>().sharedMesh = mesh;
        obj.GetComponent<MeshRenderer>().sharedMaterial = paint;
        return obj.transform;
    }

    private void Tint(int rgb)
    {
        if (palette.TryGetValue(rgb,out colour)) return;
        int x = palette.Count % 16, y = palette.Count / 16;
        atlas.SetPixel(x,y,new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
        colour = new Vector2((x+.5f)/16,(y+.5f)/16);
        palette.Add(rgb,colour);
        dirty = true;
    }

    private void Face(Vector3 a,Vector3 b,Vector3 c)
    {
        int n = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        uv.Add(colour); uv.Add(colour); uv.Add(colour);
        triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
    }

    // Connect horizontal rings. Radii can taper independently at either end.
    private void Band(Vector3 centre,Quaternion rotation,Vector3 lower,Vector3 upper,int sides)
    {
        Vector3 Point(Vector3 ring,int i)
        {
            float angle = (i+.5f)*Mathf.PI*2/sides;
            return centre + rotation * new Vector3(Mathf.Sin(angle)*ring.x,ring.y,Mathf.Cos(angle)*ring.z);
        }
        for (int i=0;i<sides;i++)
        {
            var a = Point(lower,i);
            var b = Point(upper,i+1);
            if (lower.x>0) Face(a,Point(lower,i+1),b);
            if (upper.x>0) Face(a,b,Point(upper,i));
        }
    }

    internal void Oval(Vector3 p,Vector3 size,int rgb,float tilt=0,float yaw=0)
    {
        Tint(rgb);
        var q = Quaternion.Euler(0,yaw,tilt);
        Vector3 ring = new(0,-size.y*.5f,0);
        for (int j=1;j<=6;j++)
        {
            float v = j*Mathf.PI/6;
            float r = j==6 ? 0 : Mathf.Sin(v)*.5f;
            Vector3 next = new(size.x*r,-Mathf.Cos(v)*size.y*.5f,size.z*r);
            Band(p,q,ring,next,10);
            ring = next;
        }
    }

    internal void Rod(Vector3 a,Vector3 b,float radius,int rgb,float taper=1,int sides=8,float aspect=1)
    {
        Tint(rgb);
        var q = Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
        float h = (b-a).magnitude;
        Vector3 lo = new(radius,0,radius*aspect), hi = new(radius*taper,h,radius*taper*aspect);
        Band(a,q,Vector3.zero,lo,sides);
        Band(a,q,lo,hi,sides);
        Band(a,q,hi,Vector3.up*h,sides);
    }

    internal void Box(Vector3 p,Vector3 size,int rgb)
    {
        var dy = Vector3.up*size.y*.5f;
        Rod(p-dy,p+dy,size.x*.707107f,rgb,1,4,size.z/size.x);
    }

    internal Transform Litter(int variant, Vector3 position)
    {
        const int blue=0x20AFEF, red=0xF34B38, white=0xFFF9DC, yellow=0xFFBE18, ink=0x194265;
        return Model(null,"Litter "+variant,position,m=>{
            switch (variant)
            {
                case 0: // PET bottle with shoulder and screw cap
                    m.Rod(default,new(0,.36f,0),.112f,blue);
                    m.Rod(new(0,.36f,0),new(0,.45f,0),.112f,blue,.42f);
                    m.Rod(new(0,.45f,0),new(0,.51f,0),.055f,red);
                    m.Rod(new(0,.1f,0),new(0,.24f,0),.117f,white);
                    m.Rod(new(0,.13f,0),new(0,.16f,0),.12f,red);
                    break;
                case 1:
                case 7:
                    bool news = variant==1;
                    m.Box(new(0,.03f,0),new(.54f,.06f,.38f),news?white:0xBD7538);
                    m.Box(new(0,.062f,.12f),new(.45f,.008f,.065f),news?ink:yellow);
                    for(int i=0;i<4;i++) m.Box(new(-.1f,.062f,.04f-i*.05f),new(.24f,.01f,.017f),ink);
                    m.Box(new(.14f,.064f,-.04f),new(.15f,.01f,.17f),news?blue:white);
                    break;
                case 2:
                case 11:
                    int peel = variant==2?yellow:0xFF7022;
                    for(int i=0;i<3;i++){
                        Vector3 end=Quaternion.Euler(0,i*120,0)*Vector3.forward*.24f;
                        m.Rod(new(0,.15f,0),end,.065f,peel,.35f);
                    }
                    m.Rod(new(0,.12f,0),new(.05f,.31f,0),.065f,peel,.55f);
                    break;
                case 3:
                    m.Oval(new(0,.165f,0),new(.46f,.34f,.25f),white);
                    for(int i=-1;i<=1;i+=2){
                        float x=i*.115f;
                        m.Rod(new(x-.06f,.27f,0),new(x,.46f,0),.029f,blue);
                        m.Rod(new(x+.06f,.27f,0),new(x,.46f,0),.029f,blue);
                    }
                    m.Oval(new(0,.17f,0),new(.16f,.14f,.27f),blue);
                    break;
                case 4:
                    m.Oval(new(0,.072f,0),new(.3f,.16f,.38f),red);
                    for(int i=-1;i<=1;i+=2) m.Box(new(0,.05f,.18f*i),new(.32f,.04f,.055f),yellow);
                    m.Oval(new(0,.145f,0),new(.19f,.025f,.13f),white);
                    break;
                case 6:
                    m.Rod(default,new(0,.29f,0),.09f,red,1.4f);
                    m.Rod(new(0,.29f,0),new(0,.32f,0),.14f,white);
                    m.Rod(new(0,.32f,0),new(.075f,.49f,0),.018f,blue);
                    m.Rod(new(0,.1f,0),new(0,.18f,0),.112f,white,1.05f);
                    break;
                case 9:
                case 10:
                    m.Rod(default,new(0,.065f,0),.17f,variant==9?white:blue,1.26f,12);
                    m.Rod(new(0,.065f,0),new(0,.07f,0),.16f,variant==9?0xE5BC76:white);
                    break;
                default:
                    m.Oval(new(0,.11f,0),new(.19f,.26f,.18f),white);
                    for(int i=0;i<2;i++) m.Oval(new(0,.05f+i*.2f,0),new(.29f,.11f,.28f),variant==8?red:0x86B138);
                    m.Rod(new(0,.26f,0),new(.07f,.36f,0),.019f,0x663C29);
                    break;
            }
        });
    }

    private void OnDestroy()
    {
        foreach (var mesh in meshes.Values) Destroy(mesh);
        Destroy(atlas);
        Destroy(paint);
    }
}
