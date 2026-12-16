using System.Collections.Generic;
using UnityEngine;

// Gate-local coordinates match the Area 2 paths. Actors are scenery, without physics.
public sealed class CityLife
{
    readonly Transform root;
    readonly Renderer tallHedge;
    readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
    readonly Dictionary<PrimitiveType,Mesh> meshes = new Dictionary<PrimitiveType,Mesh>();
    readonly List<Transform> cars = new List<Transform>();
    readonly List<Citizen> people = new List<Citizen>();
    const string Ink = "202D40", Glass = "295468", Ivory = "FFF2D4", Gold = "FFBD34";
    readonly string[] colors = { "E45538", "239895", "F0A32D", "5971BF", "EFA5AB", "518758" };

    public CityLife(Transform gate)
    {
        root = Group(gate,"Promenade district",0,0,0);
        root.rotation = Quaternion.identity;
        root.localScale = new Vector3(1/gate.lossyScale.x,1/gate.lossyScale.y,1/gate.lossyScale.z);
        foreach (var type in new[]{PrimitiveType.Cube,PrimitiveType.Sphere,PrimitiveType.Cylinder})
        {
            var sample = GameObject.CreatePrimitive(type);
            meshes[type] = sample.GetComponent<MeshFilter>().sharedMesh;
            sample.SetActive(false);
            if (Application.isPlaying) Object.Destroy(sample); else Object.DestroyImmediate(sample);
        }
        // Leave the existing physical boundary in place behind a low hedge.
        var hedge = gate.root.Find("North perimeter hedge barrier");
        if (hedge && hedge.TryGetComponent(out Renderer original) && original.enabled)
        {
            tallHedge = original;
            original.enabled = false;
            Part(root,"42763A",40,.29f,29.2f,80,.58f,1.1f);
            Part(root,"709943",40,.59f,29.2f,80,.11f,1.15f);
        }
        Street();
        for (int i=0;i<8;i++) cars.Add(Car(i));
        for (int i=0;i<10;i++) people.Add(Person(i));
        Animate(0);
    }

    static Transform Group(Transform parent,string name,float x,float y,float z)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition = new Vector3(x,y,z);
        return t;
    }

    Transform Part(Transform parent,string hex,float x,float y,float z,float w,float h,float d,
        PrimitiveType shape=PrimitiveType.Cube)
    {
        if (!palette.TryGetValue(hex,out var mat))
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color=color, enableInstancing=true };
            mat.SetFloat("_Smoothness",.15f);
            palette.Add(hex,mat);
        }
        var t = Group(parent,shape.ToString(),x,y,z);
        t.localScale = new Vector3(w,h,d);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[shape];
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return t;
    }

    void Street()
    {
        var street = Group(root,"Market Street",40,0,34);
        Part(street,"505565",0,-.1f,0,116,.2f,7);
        Part(street,"D1C8B9",0,0,-5,116,.18f,3);
        Part(street,"D1C8B9",0,0,6,116,.18f,5);
        for(int i=-11;i<=11;i++) Part(street,Ivory,i*5,.012f,0,2.6f,.015f,.12f);
        for(int i=-4;i<=4;i++) Part(street,Ivory,6,.024f,i*.75f,3,.015f,.39f);
        string[] paint = {"CA795C","79AFB1","F4C97F","A6B2CA","DF956E","ACBF94"};
        for(int i=0;i<12;i++)
        {
            float h = 7.2f+(i*7%4)*2.6f;
            var block=Group(street,"Shop "+i,i*9-49.5f,0,12);
            Part(block,paint[i%6],0,h/2,0,8.94f,h,9);
            Part(block,Ivory,0,h,0,9.1f,.36f,9.3f);
            Part(block,Glass,0,1.4f,-4.54f,7.8f,2.8f,.12f);
            for(int j=-1;j<=1;j++) Part(block,Ivory,j*2.3f,1.4f,-4.66f,.14f,2.8f,.12f);
            for(int j=-4;j<=4;j++)
                Part(block,j%2==0 ? colors[(i+2)%6] : Ivory,j*.93f,3,-5,.93f,.29f,1.55f).localEulerAngles=new Vector3(-12,0,0);
            for(float y=4.8f;y<h-.7f;y+=2.6f)
            for(int j=-1;j<=1;j++)
            {
                Part(block,Glass,j*2.6f,y,-4.56f,1.62f,1.65f,.14f);
                Part(block,Ivory,j*2.6f,y-.86f,-4.7f,1.92f,.14f,.39f);
            }
        }
        for(int i=-3;i<=3;i++)
        {
            float x=i*14-3;
            Part(street,Ink,x,2,-3.8f,.13f,4,.13f);
            Part(street,Ink,x,4,-3.27f,.26f,.18f,1.28f);
            Part(street,Ivory,x,3.87f,-2.94f,.23f,.1f,.56f);
        }
    }

    Transform Car(int i)
    {
        var car=Group(root,"City car "+i,0,0,0);
        var paint=colors[i%6];
        Part(car,paint,0,.64f,0,3.85f,.64f,1.72f);
        Part(car,Glass,-.13f,1.21f,0,2.25f,.6f,1.55f);
        Part(car,paint,-.17f,1.53f,0,2.3f,.12f,1.62f);
        Part(car,paint,-.26f,1.19f,0,.13f,.56f,1.59f);
        Part(car,Ink,1.94f,.53f,0,.06f,.22f,.82f);
        foreach(int side in new[]{-1,1})
        {
            Part(car,Ivory,1.94f,.76f,side*.58f,.06f,.2f,.38f);
            Part(car,"AF3032",-1.94f,.75f,side*.56f,.06f,.23f,.42f);
            foreach(int axle in new[]{-1,1})
            {
                Part(car,Ink,axle*1.22f,.36f,.82f*side,.71f,.13f,.71f,PrimitiveType.Cylinder).localEulerAngles=Vector3.right*90;
                Part(car,"BAC4CE",axle*1.22f,.36f,.96f*side,.4f,.02f,.4f,PrimitiveType.Cylinder).localEulerAngles=Vector3.right*90;
            }
        }
        return car;
    }

    sealed class Citizen
    {
        public Transform body, head, mouth;
        public readonly Transform[] arm=new Transform[2], leg=new Transform[2], knee=new Transform[2];
    }

    Citizen Person(int i)
    {
        bool mayor=i==0;
        string skin=new[]{"CC8658","844D39","F3B489","B96F4B"}[i%4];
        string coat=mayor ? "193862" : colors[i%6];
        string hair=mayor ? "C4C5BE" : i%3==1?"432A22":Ink;
        var p=new Citizen { body=Group(root,mayor?"Mayor":"Resident "+i,0,0,0) };
        var b=p.body;
        Part(b,coat,0,1.05f,0,.53f,.64f,.34f);
        Part(b,skin,0,1.4f,0,.2f,.21f,.21f);
        var head=p.head=Group(b,"Head",0,1.65f,0);
        Part(head,skin,0,0,0,.62f,.67f,.58f,PrimitiveType.Sphere);
        Part(head,hair,0,.17f,-.055f,.66f,.41f,.62f,PrimitiveType.Sphere);
        Part(head,skin,0,-.053f,.28f,.081f,.088f,.07f,PrimitiveType.Sphere);
        p.mouth=Part(head,"823F37",0,-.141f,.263f,.12f,.023f,.024f,PrimitiveType.Sphere);
        for(int j=0;j<2;j++)
        {
            int side=j*2-1;
            Part(head,skin,.302f*side,-.035f,0,.097f,.16f,.1f,PrimitiveType.Sphere);
            Part(head,Ink,.117f*side,.01f,.27f,.048f,.078f,.03f,PrimitiveType.Sphere);
            Part(head,hair,.12f*side,.077f,.257f,.094f,.022f,.027f);
            Part(head,hair,.254f*side,.086f,-.058f,.132f,.28f,.32f,PrimitiveType.Sphere);
            var arm=p.arm[j]=Group(b,"Shoulder",.33f*side,1.29f,0);
            Part(arm,coat,0,-.22f,0,.16f,.53f,.2f);
            Part(arm,skin,0,-.55f,0,.16f,.2f,.18f,PrimitiveType.Sphere);
            var leg=p.leg[j]=Group(b,"Hip",side*.14f,.78f,0);
            Part(leg,Ink,0,-.17f,0,.21f,.36f,.24f);
            var knee=p.knee[j]=Group(leg,"Knee",0,-.34f,0);
            Part(knee,Ink,0,-.16f,0,.18f,.34f,.21f);
            Part(knee,mayor?Ink:Ivory,0,-.36f,.055f,.21f,.14f,.34f);
        }
        if(mayor)
        {
            Part(b,Ivory,0,1.29f,.176f,.17f,.16f,.02f);
            Part(b,"A63242",0,1.21f,.199f,.069f,.29f,.032f);
            Part(b,Gold,0,1.045f,.224f,.115f,.77f,.03f).localEulerAngles=Vector3.forward*34;
            Part(b,Gold,.14f,1.24f,.26f,.155f,.155f,.04f,PrimitiveType.Sphere);
            Part(b,"157764",.14f,1.24f,.28f,.09f,.09f,.04f,PrimitiveType.Sphere);
            b.localPosition=new Vector3(39,.06f,18.8f);
            b.localEulerAngles=Vector3.up*180;
        }
        else if(i%2==1)
        {
            Part(head,coat,0,.24f,0,.68f,.29f,.68f,PrimitiveType.Sphere);
            Part(head,coat,0,.17f,.28f,.56f,.047f,.38f,PrimitiveType.Sphere);
        }
        return p;
    }

    public void Animate(float t,bool briefing=false)
    {
        for(int i=0;i<cars.Count;i++)
        {
            int dir=i%2==0?1:-1;
            float x=Mathf.Repeat((i/2)*28+dir*t*(dir>0?6:7)+i%2*12,112)-16;
            cars[i].localPosition=new Vector3(x,0,34-dir*1.65f);
            cars[i].localEulerAngles=Vector3.up*(dir>0?0:180);
        }
        var mayor=people[0];
        mayor.head.localEulerAngles=new Vector3(3*Mathf.Sin(t*3),6*Mathf.Sin(t*1.7f),0);
        bool speaks=briefing && (t>4 && t<8.1f || t>24 && t<28);
        mayor.mouth.localScale=new Vector3(.12f,speaks?.024f+.055f*Mathf.Abs(Mathf.Sin(16*t)):.019f,.03f);
        mayor.arm[0].localEulerAngles=new Vector3(speaks?-57+18*Mathf.Sin(t*4):0,0,-10);
        for(int i=1;i<people.Count;i++)
        {
            var p=people[i];
            float distance=t*(1.15f+.08f*(i%4))+i*9.5f;
            float length=i<=5?53:15;
            float walk=Mathf.PingPong(distance,length);
            float direction=Mathf.Repeat(distance,2*length)<length?90:-90;
            float cycle=distance*4.55f;
            Vector3 pos=i<=5 ? new Vector3(15+walk,.09f,i%2==0?38.35f:39.83f)
                : i<=7 ? new Vector3(35+walk,.055f,i==6?19.58f:20.24f)
                : new Vector3(28.5f,.055f,2+walk);
            if(i>=8){pos.x+=i==8?.78f:-.78f;direction-=90;}
            pos.y+=.032f*Mathf.Abs(Mathf.Cos(cycle));
            p.body.localPosition=pos;
            p.body.localEulerAngles=Vector3.up*direction;
            for(int j=0;j<2;j++)
            {
                float phase=cycle+Mathf.PI*j;
                float swing=22*Mathf.Sin(phase);
                p.arm[j].localEulerAngles=Vector3.left*swing;
                p.leg[j].localEulerAngles=Vector3.right*(swing-6);
                p.knee[j].localEulerAngles=Vector3.right*(8+26*Mathf.Max(0,-Mathf.Cos(phase)));
            }
        }
    }

    public void Dispose()
    {
        if (tallHedge) tallHedge.enabled = true;
        foreach(var mat in palette.Values)
            if(Application.isPlaying) Object.Destroy(mat); else Object.DestroyImmediate(mat);
        if(root && Application.isPlaying) Object.Destroy(root.gameObject);
    }
}
