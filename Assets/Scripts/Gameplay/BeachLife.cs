using System.Collections.Generic;
using UnityEngine;

// Decorative traffic has no gameplay colliders. Separate circuits keep the pier approach clear.
public sealed class BeachLife : MonoBehaviour
{
    private const int Ink=0x163149, Cream=0xFFF5DE, Foam=0xCAFCFA, Sea=0x10ABA5,
        Coral=0xFA5934, Sun=0xFFB923, Skin=0xB96A41, Green=0x548641;
    private BeachModels art;
    private Boat boat;
    private Transform wheel, wake;
    private readonly List<Route> routes = new();
    private readonly List<Joint> joints = new();

    private struct Route
    {
        internal Transform root;
        internal Vector3 centre;
        internal float width, length, speed, phase, bob, roll, height, period, duration;
        internal Transform spray;
    }

    private struct Joint
    {
        internal Transform part;
        internal Vector3 axis;
        internal float speed, amount, phase;
    }

    private Transform Circuit(string label,Vector3 centre,float width,float length,float speed,float phase,float bob,float roll, float height=0,float period=0,float duration=0)
    {
        var root = new GameObject(label).transform;
        root.SetParent(transform,false);
        routes.Add(new Route { root=root, centre=centre, width=width, length=length,
            speed=speed, phase=phase, bob=bob, roll=roll, height=height, period=period, duration=duration,
            spray=height>0 ? art.Model(transform,"Breach spray",default,m=>{
                for(int i=0;i<14;i++)
                {
                    Vector3 dir=Quaternion.Euler(0,i*137,0)*Vector3.forward;
                    m.Oval(dir*(.6f+i%4*.17f)+Vector3.up*(.14f+i%3*.18f),new(.18f,.29f,.18f),Foam);
                }
            }) : null });
        return root;
    }

    private void Swing(Transform part,Vector3 axis,float amount,float speed,float phase=0)
    {
        joints.Add(new Joint { part=part,axis=axis,amount=amount,speed=speed,phase=phase });
    }

    private void Update()
    {
        float t=Time.time;
        foreach(var r in routes)
        {
            float a=t*r.speed+r.phase;
            float wave=t*1.7f+r.phase;
            Vector3 p=r.centre+new Vector3(r.width*Mathf.Cos(a),r.bob*Mathf.Sin(wave),r.length*Mathf.Sin(a));
            var heading=new Vector3(-r.width*Mathf.Sin(a),0,r.length*Mathf.Cos(a))*Mathf.Sign(r.speed);
            if (r.height>0)
            {
                float dt=Mathf.Repeat(t+r.phase*3,r.period)-r.period*.5f;
                float u=dt*2/r.duration;
                if (Mathf.Abs(u)<1)
                {
                    // Ease into the leap and follow the tangent back down to swimming depth.
                    float lift=1-u*u;
                    p.y+=r.height*lift*lift;
                    heading.y=-8*r.height*u*lift/r.duration;
                }
                float splash=Mathf.Clamp01(1-Mathf.Abs(p.y)/.85f);
                r.spray.gameObject.SetActive(splash>0);
                if(splash>0)
                {
                    r.spray.position=new Vector3(p.x,0,p.z);
                    r.spray.localScale=Vector3.one*((r.height>4?2.4f:1)*splash);
                }
            }
            r.root.SetPositionAndRotation(p,Quaternion.LookRotation(heading)*Quaternion.Euler(0,0,r.roll*Mathf.Cos(wave)));
        }
        foreach(var j in joints)
            j.part.localRotation=Quaternion.AngleAxis(j.amount*Mathf.Sin(t*j.speed+j.phase),j.axis);
        if (!boat) return;
        wheel.localRotation=Quaternion.Euler(0,0,-boat.Steering*48);
        if (wake.gameObject.activeSelf != (boat.SpeedKmh>3)) wake.gameObject.SetActive(boat.SpeedKmh>3);
        wake.localScale=new Vector3(1,1,Mathf.Clamp01(boat.SpeedKmh/30f));
    }

    internal Transform Build(BeachModels models,Boat playerBoat)
    {
        art=models;
        boat=playerBoat;
        var dock=art.Model(transform,"Boat parking",Vector3.zero,m=>{
            foreach(float end in new[]{-4f,4f})
            {
                m.Rod(new(0,-.2f,end),new(0,.34f,end),.31f,Sun,.58f);
                m.Rod(new(0,.34f,end),new(0,.55f,end),.11f,Cream);
                m.Rod(new(0,.55f,end),new(0,.72f,end),.11f,Coral);
            }
            m.Rod(new(2,-.4f,-3.5f),new(2,2.6f,-3.5f),.068f,Ink);
            m.Box(new(2,2.45f,-3.5f),new(.14f,1.34f,1.15f),Cream);
            m.Box(new(2,2.45f,-3.5f),new(.16f,1.2f,1.02f),0x1669CA);
            // The post is visible from both the pier and the sea.
            for(int face=-1;face<=1;face+=2)
            {
                float x=2-face*.086f;
                m.Box(new(x,2.45f,-3.5f+face*.22f),new(.016f,.86f,.14f),Cream);
                m.Box(new(x,2.87f,-3.5f),new(.02f,.14f,.55f),Cream);
                m.Box(new(x,2.45f,-3.5f),new(.02f,.14f,.55f),Cream);
                m.Box(new(x,2.66f,-3.5f-face*.22f),new(.016f,.44f,.14f),Cream);
            }
        });
        dock.SetPositionAndRotation(SeaCleanup.Berth,Quaternion.Euler(0,90,0));
        art.Model(boat.transform,"Console",default,m=>{
            m.Rod(new(0,.24f,0),new(0,1.22f,0),.072f,Ink);
            m.Box(new(0,1.15f,0),new(.55f,.22f,.21f),Sea);
        });
        wheel=art.Model(boat.transform,"Helm",new(0,1.23f,-.14f),m=>{
            Vector3 Rim(int i)=>Quaternion.Euler(0,0,i*22.5f)*Vector3.right*.23f;
            for(int i=0;i<16;i++) m.Rod(Rim(i),Rim(i+1),.029f,i==3 || i==4 ? Sun : Ink);
            for(int i=0;i<3;i++) m.Rod(default,Quaternion.Euler(0,0,i*120+30)*Vector3.right*.23f,.019f,Cream);
            m.Oval(default,new(.105f,.105f,.08f),Sun);
        });
        wake=Wake(boat.transform,-2.25f,1f);
        for(int i=0;i<4;i++) Surfer(i);
        for(int i=0;i<3;i++) FishingBoat(i);
        for(int i=0;i<2;i++) Freighter(i);
        for(int i=0;i<6;i++)
        {
            Turtle(i);
            Octopus(i);
        }
        for(int i=0;i<2;i++)
        {
            Whale(i);
            TourBoat(i);
            for(int j=0;j<3;j++) Dolphin(i,j);
        }
        for(int i=0;i<9;i++) Shoal(i);
        Update();
        return dock;
    }

    private Transform Wake(Transform parent,float stern,float width)
    {
        var trail=art.Model(parent,"Wake",new(0,.08f,stern),m=>{
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<7;i++)
                    m.Oval(new(side*(.65f+i*.19f),0,-i*.48f),new(.32f-i*.03f,.075f,.72f),Foam,0,-side*21);
        });
        trail.localScale=new(width,1,width);
        return trail;
    }

    private void Person(Transform parent,bool fisher,int shirt,int index)
    {
        var torso=art.Model(parent,"Rider "+shirt,new(0,.77f,0),m=>{
            m.Oval(new(0,.29f,0),new(.49f,.7f,.34f),shirt);
            m.Oval(new(0,.77f,.045f),new(.35f,.4f,.36f),Skin);
            m.Oval(new(0,.89f,0),new(.38f,.23f,.39f),Ink);
            if(fisher){
                m.Oval(new(0,.94f,0),new(.66f,.06f,.66f),Sun);
                m.Rod(new(0,.96f,0),new(0,1.15f,0),.235f,Sun,.25f);
            }
            for(int side=-1;side<=1;side+=2){
                m.Oval(new(side*.068f,.79f,.21f),new(.037f,.045f,.025f),Ink);
                Vector3 elbow=fisher ? new(side*.29f,.24f,.24f) : new(side*.49f,.39f,side*.15f);
                Vector3 hand=fisher ? new(side*.18f,.27f,.54f) : new(side*.75f,.51f,side*.37f);
                m.Rod(new(side*.16f,.49f,0),elbow,.087f,shirt,.8f);
                m.Rod(elbow,hand,.069f,Skin,.75f);
                m.Oval(hand,Vector3.one*.12f,Skin);
            }
        });
        Swing(torso,fisher?Vector3.right:Vector3.forward,fisher?18:23,fisher?1.5f:2.2f,index);
        art.Model(parent,fisher?"Deck boots":"Surf stance",default,m=>{
            for(int side=-1;side<=1;side+=2){
                var foot=new Vector3(side*.14f,.06f,fisher?0:side*.36f);
                var knee=foot*.7f+new Vector3(.09f,.34f,.11f);
                m.Rod(foot,knee,.072f,fisher?Ink:Skin,1.18f);
                m.Rod(knee,new(side*.103f,.8f,0),.105f,Ink,1.2f);
                m.Oval(foot,new(.16f,.12f,.28f),fisher?Ink:Skin);
            }
        });
    }

    private void Surfer(int i)
    {
        float z=i switch { 0=>-122, 1=>-24, 2=>26, _=>113 };
        var root=Circuit("Surfer",new(27,.13f,z),8,19,.25f,i*1.4f,.085f,13);
        int colour=i%2==0?Coral:Sea;
        art.Model(root,"Longboard "+colour,default,m=>{
            m.Oval(default,new(.7f,.18f,2.92f),colour);
            m.Oval(new(0,.044f,0),new(.26f,.114f,2.54f),Cream);
            m.Oval(new(0,-.1f,-.45f),new(1.32f,.23f,2.1f),Foam);
        });
        Person(root,false,i%2==0?Sun:0xAA56E8,i);
        Wake(root,-1,.62f);
    }

    private void FishingBoat(int i)
    {
        var root=Circuit("Net fishing",new(55,0,-118+109*i),11,24,.075f,i*2,.055f,3);
        art.Model(root,"Fishing skiff",default,m=>{
            m.Rod(new(0,-.25f,0),new(0,.54f,0),.72f,Sea,1.44f,10,2.65f);
            m.Rod(new(0,.54f,0),new(0,.67f,0),1.06f,Cream,1,10,2.65f);
            m.Rod(new(0,.67f,0),new(0,.69f,0),.92f,0xAE6838,1,10,2.67f);
            m.Box(new(0,.91f,1.14f),new(.94f,.48f,.72f),Coral);
            m.Box(new(0,1.17f,1.14f),new(1,.07f,.78f),Cream);
            m.Rod(new(-.56f,.66f,.48f),new(-.56f,3,.48f),.035f,Ink);
            m.Box(new(-.56f,2.8f,.12f),new(.04f,.38f,.7f),Sun);
        });
        var crew=new GameObject("Fisher").transform;
        crew.SetParent(root,false);
        crew.localPosition=new(.46f,.69f,-.6f);
        crew.localRotation=Quaternion.Euler(0,90,0);
        Person(crew,true,Coral,i);
        var net=art.Model(crew,"Seine net",new(0,1.04f,.53f),m=>{
            Vector3 Knot(int x,int y)=>new((x-5)*(.05f+.043f*y),-y*.24f,y*.27f);
            for(int y=0;y<=8;y++)
                for(int x=0;x<=10;x++){
                    if(x<10) m.Rod(Knot(x,y),Knot(x+1,y),.012f,Cream,1,4);
                    if(y<8) m.Rod(Knot(x,y),Knot(x,y+1),.014f,Ink,1,4);
                    if(y==7 && x%2==0) m.Oval(Knot(x,y),Vector3.one*.18f,Sun);
                }
        });
        Swing(net,Vector3.right,7,1.5f,i);
        Wake(root,-2.4f,1);
    }

    private void Freighter(int i)
    {
        var root=Circuit("Container ship",new(158,0,0),23,171,.041f,i*Mathf.PI,.11f,1);
        art.Model(root,"Ocean carrier",default,m=>{
            m.Rod(new(0,-1.2f,0),new(0,.6f,0),3.1f,Coral,1.15f,12,4);
            m.Rod(new(0,.6f,0),new(0,2.7f,0),3.57f,Ink,1.08f,12,4);
            m.Box(new(0,4,-8),new(5,3,4),Cream);
            m.Box(new(0,6,-8),new(5.7f,1.1f,3.6f),Cream);
            m.Box(new(0,6.1f,-8),new(5.8f,.57f,3.7f),Ink);
            m.Rod(new(0,5,-10),new(0,7.7f,-10),.84f,Coral);
            m.Rod(new(0,7.7f,-10),new(0,8,-10),.86f,Ink);
            m.Rod(new(0,6,-7),new(0,9,-7),.09f,Cream);
            int[] colours={Sea,Sun,Coral,0x376CCB};
            for(int x=-1;x<=1;x++)
                for(int z=0;z<4;z++)
                    for(int y=0;y<2;y++)
                        m.Box(new(x*1.8f,3.56f+y*1.8f,-3+z*3.73f),new(1.72f,1.72f,3.6f),colours[(x+z+y+1)%4]);
        });
        Wake(root,-12,4);
    }

    private void Turtle(int i)
    {
        var root=Circuit("Sea turtle",new(74+i%3*21,-2.15f,-123+48*i),7,13,.19f,i,.32f,5);
        art.Model(root,"Hawksbill",default,m=>{
            m.Oval(default,new(1.08f,.51f,1.45f),Green);
            m.Oval(new(0,-.09f,0),new(1.12f,.26f,1.5f),0xE7BD65);
            m.Oval(new(0,.02f,.79f),new(.37f,.37f,.49f),0xA1C663);
            for(int j=-1;j<=1;j++)
                m.Oval(new(0,.233f-.04f*j*j,j*.34f),new(.47f,.085f,.37f),0x29583D);
            for(int s=-1;s<=1;s+=2){
                m.Oval(new(.15f*s,.08f,.88f),Vector3.one*.085f,Ink);
                m.Oval(new(.38f*s,-.1f,-.65f),new(.31f,.12f,.51f),Green,0,-s*28);
            }
        });
        for(int s=-1;s<=1;s+=2){
            var fin=art.Model(root,"Paddle "+s,new(.38f*s,-.065f,.39f),m=>
                m.Oval(new(.35f*s,0,-.13f),new(.92f,.13f,.32f),0x86A847,0,23*s));
            Swing(fin,Vector3.forward,37*s,2.7f,i);
        }
    }

    private void Octopus(int i)
    {
        var site=new Vector3(90+i%3*20,0,-122+i*46);
        if (!Physics.Raycast(site,Vector3.down,out var floor,38,~0,QueryTriggerInteraction.Ignore)) return;
        site.y=floor.point.y+.98f;
        var root=Circuit("Reef octopus",site,.48f,.56f,.6f,i,.2f,5);
        const int violet=0xBF4496;
        art.Model(root,"Mantle",default,m=>{
            m.Oval(default,new(.87f,1.08f,.92f),violet);
            for(int s=-1;s<=1;s+=2){
                m.Oval(new(.22f*s,0,.37f),Vector3.one*.21f,Cream);
                m.Oval(new(.22f*s,0,.46f),Vector3.one*.125f,Ink);
            }
        });
        for(int j=0;j<8;j++){
            var pivot=new GameObject("Arm").transform;
            pivot.SetParent(root,false);
            pivot.localRotation=Quaternion.Euler(0,45*j,0);
            var arm=art.Model(pivot,"Tentacle",new(0,-.24f,.15f),m=>{
                m.Rod(default,new(0,-.37f,.34f),.134f,violet,.7f);
                m.Rod(new(0,-.37f,.34f),new(0,-.43f,.65f),.096f,violet,.64f);
                m.Rod(new(0,-.43f,.65f),new(0,-.24f,.77f),.063f,violet,.36f);
                m.Oval(new(0,-.46f,.39f),Vector3.one*.08f,0xFF9AAC);
            });
            Swing(arm,Vector3.right,16,3,j*.86f);
        }
    }

    private void Dolphin(int pod,int index)
    {
        const int blue=0x407DA1;
        var root=Circuit("Dolphin",new(108,-1.55f,pod==0?-74:80),
            16+index*1.7f,34+index*2,.28f,pod*2+index*.23f,.09f,5,3.75f,6.7f,2.45f);
        art.Model(root,"Bottlenose",default,m=>{
            m.Oval(default,new(.67f,.7f,1.94f),blue);
            m.Oval(new(0,-.14f,.14f),new(.61f,.47f,1.68f),Foam);
            m.Oval(new(0,.04f,.66f),new(.55f,.52f,.7f),blue);
            m.Oval(new(0,-.09f,1),new(.24f,.16f,.64f),blue);
            m.Rod(new(0,.25f,0),new(0,.69f,-.27f),.128f,blue,.08f,7,1.65f);
            for(int s=-1;s<=1;s+=2)
            {
                m.Oval(new(.253f*s,.04f,.75f),Vector3.one*.072f,Ink);
                m.Rod(new(.24f*s,-.09f,.28f),new(.68f*s,-.31f,-.16f),.114f,blue,.08f);
            }
        });
        var tail=art.Model(root,"Dolphin flukes",new(0,0,-.61f),m=>{
            m.Rod(default,new(0,0,-.74f),.24f,blue,.32f);
            for(int s=-1;s<=1;s+=2)
                m.Oval(new(.21f*s,0,-.77f),new(.56f,.075f,.23f),blue,0,s*24);
        });
        Swing(tail,Vector3.right,17,5.6f,index);
    }

    private void TourBoat(int i)
    {
        // The port rail faces the pod on this counterclockwise route.
        var ship=Circuit("Wildlife tour",new(108,0,i==0?-74:80),28,48,.095f,i*2,.08f,1.4f);
        art.Model(ship,"Observation vessel",default,m=>{
            m.Rod(new(0,-.48f,0),new(0,.85f,0),1.58f,Ink,1.25f,16,2.95f);
            m.Rod(new(0,.85f,0),new(0,1.03f,0),2,Coral,1,16,2.95f);
            m.Rod(new(0,1.03f,0),new(0,1.21f,0),2,Cream,1,16,2.95f);
            m.Box(new(.55f,2.08f,-.65f),new(1.55f,1.8f,4.1f),Cream);
            m.Box(new(.55f,2.51f,-.65f),new(1.59f,.66f,4.14f),Ink);
            m.Box(new(.55f,3.05f,-.65f),new(1.96f,.2f,4.5f),Sea);
            m.Rod(new(.5f,3,0),new(.5f,4.28f,0),.047f,Ink);
            m.Box(new(.5f,4,-.38f),new(.05f,.42f,.8f),Sun);
            Vector3 Rail(int n)=>new(1.9f*Mathf.Cos(n*Mathf.PI/12),2.08f,5.6f*Mathf.Sin(n*Mathf.PI/12));
            for(int n=0;n<24;n++)
            {
                m.Rod(Rail(n),Rail(n+1),.044f,Cream);
                m.Rod(Rail(n),Rail(n)-Vector3.up*.9f,.034f,Cream);
            }
        });
        int[] shirts={Coral,Sun,Sea,0xAA56E8,Green,Cream};
        for(int j=0;j<shirts.Length;j++)
        {
            var guest=new GameObject("Whale watcher").transform;
            guest.SetParent(ship,false);
            float z=(j-2.5f)*1.22f;
            guest.localPosition=new(-1.42f+.038f*z*z,1.21f,z);
            guest.localRotation=Quaternion.Euler(0,-90+z*5,0);
            Person(guest,true,shirts[j],j);
        }
        Wake(ship,-5.4f,1.8f);
    }

    private void Whale(int i)
    {
        var root=Circuit("Whale",new(108,-3.5f,i==0?-74:80),11,28,.16f,i*2,.18f,4,6,15,3.8f);
        const int slate=0x325677;
        art.Model(root,"Humpback",default,m=>{
            m.Oval(default,new(2.85f,2.59f,8.4f),slate);
            m.Oval(new(0,-.57f,.65f),new(2.56f,1.61f,7),0x9CCAD8);
            m.Oval(new(0,1,-1.22f),new(.26f,1,1.19f),slate);
            for(int s=-1;s<=1;s+=2){
                m.Oval(new(s*1.16f,.04f,2.31f),Vector3.one*.205f,Ink);
                m.Oval(new(s*1.96f,-.43f,.12f),new(3.54f,.36f,.82f),slate,-s*18,s*29);
            }
        });
        var tail=art.Model(root,"Flukes",new(0,0,-2.84f),m=>{
            m.Rod(default,new(0,0,-2.58f),.81f,slate,.36f);
            for(int s=-1;s<=1;s+=2)
                m.Oval(new(s*.89f,0,-2.68f),new(2.49f,.28f,1.08f),slate,0,23*s);
        });
        Swing(tail,Vector3.right,21,2.1f,i);
    }

    private void Shoal(int i)
    {
        int[] colours={0xFF702A,0x29C8DD,0xFFE22C};
        int colour=colours[i%3];
        var root=Circuit("Reef fish",new(81+32*(i%3),-3.8f,-137+i*33),6,9,.35f,i,.65f,7);
        for(int j=0;j<6;j++){
            var fish=art.Model(root,"Butterfly fish "+colour,new((j%3-1)*.92f,Mathf.Sin(j)*.62f,j*.64f),m=>{
                m.Oval(default,new(.21f,.51f,.71f),colour);
                m.Oval(new(0,0,-.092f),new(.22f,.52f,.124f),Ink);
                m.Oval(new(0,0,.064f),new(.222f,.507f,.081f),Cream);
                m.Rod(new(0,0,-.28f),new(0,0,-.5f),.024f,colour,2,6,4);
                for(int s=-1;s<=1;s+=2) m.Oval(new(.081f*s,.05f,.2f),Vector3.one*.064f,Ink);
            });
            Swing(fish,Vector3.up,14,7,j);
        }
    }
}
