using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Coordinates use the lower left of the finished picture as the origin.
// Mirrored profiles share exactly the same samples on both sides of every cut.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class JigsawPiece : MaskableGraphic, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float Cell = 122;
    private const float TrayScale = .51f;
    private NatureCentre owner;
    private Texture picture;
    private Vector2 home, destination, grab;
    private int index;
    private int? pointer;
    private bool placed;
    public override Texture mainTexture => picture;
    private static readonly Vector2[] profile = {
        new(.32f,0),new(.39f,.01f),new(.42f,.038f),new(.405f,.08f),
        new(.385f,.13f),new(.39f,.17f),new(.42f,.21f),new(.46f,.23f),
        new(.5f,.238f),new(.54f,.23f),new(.58f,.21f),new(.61f,.17f),
        new(.615f,.13f),new(.595f,.08f),new(.58f,.038f),new(.61f,.01f),new(.68f,0)
    };

    public void Setup(NatureCentre host, Texture texture, int id, Vector2 slot, Vector2 board)
    {
        color = Color.white;
        owner = host;
        picture = texture;
        index = id;
        home = slot;
        destination = board + Cell * new Vector2(id%8-3.5f,id/8-1.5f);
        ResetPosition();
        SetVerticesDirty();
    }

    private void ResetPosition()
    {
        rectTransform.anchoredPosition = home;
        transform.localScale = Vector3.one * TrayScale;
        pointer = null;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        int x=index%8, y=index/8;
        var path = new List<Vector2>();
        float sign = ((x+y)%2==0) ? 1 : -1;
        void Side(Vector2 start,Vector2 dir,bool flat)
        {
            path.Add(start);
            if (flat) return;
            var normal = new Vector2(dir.y,-dir.x)*sign;
            foreach (var v in profile) path.Add(start+dir*v.x+normal*v.y);
        }
        Side(Vector2.zero,Vector2.right,y==0);
        Side(Vector2.right,Vector2.up,x==7);
        Side(Vector2.one,Vector2.left,y==3);
        Side(Vector2.up,Vector2.down,x==0);
        var ring = new List<int>();
        foreach (var p in path)
        {
            ring.Add(ring.Count);
            mesh.AddVert((p-Vector2.one*.5f)*Cell,color,new Vector2((x+p.x)/8,(y+p.y)/4));
        }
        // Ear clipping also handles the concave necks of the tabs.
        while (ring.Count>=3)
        {
            bool cut=false;
            for (int i=0;i<ring.Count;i++)
            {
                int a=ring[(i+ring.Count-1)%ring.Count], b=ring[i], c=ring[(i+1)%ring.Count];
                if (Cross(path[a],path[b],path[c])<=0) continue;
                bool inside=false;
                foreach (int k in ring)
                {
                    if (k==a || k==b || k==c) continue;
                    if (Cross(path[a],path[b],path[k])>=0 && Cross(path[b],path[c],path[k])>=0 &&
                        Cross(path[c],path[a],path[k])>=0) { inside=true; break; }
                }
                if (inside) continue;
                mesh.AddTriangle(a,c,b);
                ring.RemoveAt(i);
                cut=true;
                break;
            }
            if (!cut) break;
        }
    }

    private static float Cross(Vector2 a,Vector2 b,Vector2 p) =>
        (b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x);

    private Vector2 Local(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent,
            e.position,e.pressEventCamera,out var point);
        return point;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (placed || pointer.HasValue || !owner.BeginPiece(this)) return;
        pointer=e.pointerId;
        grab=Vector2.ClampMagnitude(Local(e)-home,28);
        transform.SetAsLastSibling();
        transform.localScale=Vector3.one;
    }

    public void OnDrag(PointerEventData e)
    {
        if (pointer==e.pointerId) rectTransform.anchoredPosition=Local(e)-grab;
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (pointer!=e.pointerId || placed) return;
        OnDrag(e);
        pointer=null;
        placed=Vector2.Distance(rectTransform.anchoredPosition,destination)<Cell*.46f;
        if (placed)
        {
            rectTransform.anchoredPosition=destination;
            raycastTarget=false;
        }
        else ResetPosition();
        owner.EndPiece(this,placed);
    }
}
