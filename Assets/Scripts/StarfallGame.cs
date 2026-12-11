using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// STARFALL: self-contained arcade space shooter.
/// All artwork, particles, UI and audio are generated at runtime.
/// Unity 2022.3 / Built-in Render Pipeline.
/// </summary>
public class StarfallGame : MonoBehaviour
{
    class Body { public Transform t; public float hp, maxHp, speed, fire, phase; public bool boss; public int kind; }
    class Bolt { public Transform t; public float speed; public bool hostile; public int damage; }
    class Particle { public Transform t; public Vector3 velocity; public float life, maxLife, size; public Color color; }
    class Star { public Transform t; public float speed, twinkle, phase; SpriteRenderer sr; public Star(Transform tr,float sp,float tw,float ph){t=tr;speed=sp;twinkle=tw;phase=ph;sr=tr.GetComponent<SpriteRenderer>();} public void Tick(float dt,float time){t.position+=Vector3.down*speed*dt;if(t.position.y < -11)t.position=new Vector3(Random.Range(-9.2f,9.2f),11,2);float a=.35f+.55f*(.5f+.5f*Mathf.Sin(time*twinkle+phase));sr.color=new Color(.55f,.78f,1,a);} }
    public static StarfallGame Instance;
    readonly List<Body> enemies=new List<Body>();
    readonly List<Bolt> bolts=new List<Bolt>();
    readonly List<Particle> particles=new List<Particle>();
    readonly List<Star> stars=new List<Star>();
    readonly List<Transform> scenery=new List<Transform>();
    Transform player, playerGlow, engineFlame, backgroundTransform;
    Sprite pixel, shipSprite, enemySprite, bossSprite, starSprite, glowSprite, rockSprite, backgroundSprite;
    Texture2D pixelTex;
    Camera cam;
    int score,best,wave=1,lives=3,kills,baseHp=100;
    float elapsed,spawnClock,fireClock,invuln,waveClock,shake,comboClock;
    int combo;
    bool started,paused,gameOver,muted;
    AudioSource audioSource;
    AudioClip shotClip, boomClip, hitClip, bossClip;
    GUIStyle title, sub, hud, tiny, button, big;
    const float XMIN=-8.5f,XMAX=8.5f,YMIN=-9.4f,YMAX=9.4f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){ if(FindObjectOfType<StarfallGame>()==null) new GameObject("STARFALL Runtime").AddComponent<StarfallGame>(); }

    void Awake(){
        if(Instance!=null&&Instance!=this){Destroy(gameObject);return;} Instance=this;
        Application.targetFrameRate=60; Screen.sleepTimeout=SleepTimeout.NeverSleep;
        best=PlayerPrefs.GetInt("STARFALL_BEST",0);
        BuildArt(); SetupCamera(); BuildBackdrop(); BuildAudio(); CreatePlayer();
    }
    void BuildArt(){
        pixelTex=new Texture2D(1,1,TextureFormat.RGBA32,false);pixelTex.SetPixel(0,0,Color.white);pixelTex.Apply();
        pixel=Sprite.Create(pixelTex,new Rect(0,0,1,1),new Vector2(.5f,.5f),1);
        backgroundSprite=Resources.Load<Sprite>("STARFALL_Background");
        shipSprite=MakePolygon("Player",64,64,(x,y)=>{
            float ax=Mathf.Abs(x), yy=y;
            bool hull= (yy>-.78f&&yy<.78f&&ax < Mathf.Lerp(.06f,.48f,(yy+.78f)/1.56f));
            bool wing=(yy>-.65f&&yy<.08f&&ax<.92f-(yy+.65f)*.45f);
            bool cockpit=yy>.02f&&yy<.56f&&ax<.15f;
            bool fin=yy<-.38f&&yy>-.82f&&ax>.25f&&ax<.43f;
            return hull||wing||cockpit||fin;
        },new Color(.1f,.78f,1f),true);
        enemySprite=MakePolygon("Enemy",64,64,(x,y)=>{
            float a=Mathf.Abs(x);
            return y<.55f&&y>-.58f&&a<(.82f-Mathf.Abs(y)*.48f) || (y<-.2f&&y>-.75f&&a<.92f);
        },new Color(1f,.27f,.32f),true);
        bossSprite=MakePolygon("Boss",128,96,(x,y)=>{
            float a=Mathf.Abs(x);
            return (y<.58f&&y>-.52f&&a<.85f-Mathf.Abs(y)*.3f)||(y<.1f&&y>-.65f&&a<1f)||(y>.25f&&y<.8f&&a<.35f);
        },new Color(.78f,.18f,.8f),true);
        rockSprite=MakePolygon("Asteroid",64,64,(x,y)=>x*x*1.1f+y*y<.72f+Mathf.Sin(x*17f+y*9f)*.035f,new Color(.48f,.54f,.68f),false);
        starSprite=MakeDisc("Star",32,new Color(.7f,.86f,1f));
        glowSprite=MakeDisc("Glow",64,Color.white);
    }
    delegate bool PixelTest(float x,float y);
    Sprite MakePolygon(string n,int w,int h,PixelTest test,Color baseColor,bool outline){
        Texture2D tex=new Texture2D(w,h,TextureFormat.RGBA32,false);tex.filterMode=FilterMode.Bilinear;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float nx=(x-w*.5f)/(w*.5f),ny=(y-h*.5f)/(h*.5f);
            bool on=test(nx,ny);Color c=Color.clear;
            if(on){float edge=Mathf.Clamp01(1-Mathf.Max(Mathf.Abs(nx),Mathf.Abs(ny))*.24f);c=baseColor*edge;if(outline&& (x<2||y<2||x>w-3||y>h-3))c*=.7f;}
            tex.SetPixel(x,y,c);
        }tex.Apply();return Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),64);
    }
    Sprite MakeDisc(string n,int size,Color color){
        Texture2D tex=new Texture2D(size,size,TextureFormat.RGBA32,false);tex.filterMode=FilterMode.Bilinear;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(size/2f,size/2f))/(size*.5f);float a=Mathf.Clamp01((1-d)*5f);tex.SetPixel(x,y,new Color(color.r,color.g,color.b,a));}
        tex.Apply();return Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),size);
    }
    void SetupCamera(){
        cam=Camera.main;if(!cam){GameObject c=new GameObject("Main Camera");cam=c.AddComponent<Camera>();c.tag="MainCamera";}
        cam.orthographic=true;cam.orthographicSize=10;cam.transform.position=new Vector3(0,0,-20);cam.backgroundColor=new Color(.008f,.012f,.045f);
    }
    Transform SpriteObj(string n,Sprite sp,Vector3 pos,Vector2 size,Color color,int order=0,Transform parent=null){
        GameObject g=new GameObject(n);g.transform.position=pos;if(parent)g.transform.SetParent(parent,true);g.transform.localScale=new Vector3(size.x,size.y,1);
        var r=g.AddComponent<SpriteRenderer>();r.sprite=sp;r.color=color;r.sortingOrder=order;return g.transform;
    }
    Transform Glow(string n,Vector3 p,float size,Color c,int order=-2,Transform parent=null){
        var t=SpriteObj(n,glowSprite,p,Vector2.one*size,c,order,parent);return t;
    }
    void BuildBackdrop(){
        // Hand-crafted galaxy illustration, stretched to fill the 16:9 play area.
        if(backgroundSprite!=null){
            backgroundTransform=SpriteObj("Galaxy Background",backgroundSprite,new Vector3(0,0,8),Vector2.one,Color.white,-100);
            FitBackground();
        }
        // Soft procedural nebula clouds
        for(int i=0;i<10;i++){
            Color c= i%2==0?new Color(.12f,.12f,.55f,.08f):new Color(.05f,.48f,.62f,.055f);
            var n=Glow("Nebula",new Vector3(Random.Range(-8f,8f),Random.Range(-8f,9f),5),Random.Range(3f,7f),c, -10);
            n.localScale=new Vector3(Random.Range(3f,7f),Random.Range(2f,5f),1);scenery.Add(n);
        }
        for(int i=0;i<145;i++){
            float s=Random.Range(.025f,.09f);var t=SpriteObj("Star",starSprite,new Vector3(Random.Range(XMIN,XMAX),Random.Range(YMIN,YMAX),2),Vector2.one*s,Color.white,-5);
            stars.Add(new Star(t,Random.Range(.35f,2.6f),Random.Range(1f,4f),Random.value*6.28f));
        }
        for(int i=0;i<24;i++){
            var t=SpriteObj("Distant shard",rockSprite,new Vector3(Random.Range(XMIN,XMAX),Random.Range(YMIN,YMAX),3),Vector2.one*Random.Range(.08f,.22f),new Color(.45f,.55f,.85f,.22f),-4);
            scenery.Add(t);
        }
    }
    void FitBackground(){
        if(!backgroundTransform||!backgroundSprite||!cam)return;
        // Cover the complete camera view on every aspect ratio; crop edges rather than leave bars.
        float viewHeight=cam.orthographicSize*2f;
        float viewWidth=viewHeight*cam.aspect;
        Vector2 spriteSize=backgroundSprite.bounds.size;
        float scale=Mathf.Max(viewWidth/Mathf.Max(.001f,spriteSize.x),viewHeight/Mathf.Max(.001f,spriteSize.y))*1.015f;
        backgroundTransform.localScale=Vector3.one*scale;
        backgroundTransform.position=new Vector3(cam.transform.position.x,cam.transform.position.y,8f);
    }
    void BuildAudio(){
        audioSource=gameObject.AddComponent<AudioSource>();audioSource.loop=false;audioSource.playOnAwake=false;
        shotClip=Tone("Laser",880,.075f,.18f,true);boomClip=Tone("Explosion",95,.32f,.22f,false);hitClip=Tone("Impact",180,.18f,.24f,false);bossClip=Tone("Boss",65,.5f,.18f,false);
    }
    AudioClip Tone(string n,float f,float duration,float volume,bool sweep){
        int rate=22050,count=Mathf.CeilToInt(rate*duration);float[] data=new float[count];
        for(int i=0;i<count;i++){float t=i/(float)rate;float hz=sweep?f*(1f-t/duration*.72f):f;float env=Mathf.Pow(1-i/(float)count,2);data[i]=Mathf.Sin(2*Mathf.PI*hz*t)*env*volume;}
        AudioClip c=AudioClip.Create(n,count,1,rate,false);c.SetData(data,0);return c;
    }
    void Sfx(AudioClip c,float pitch=1){if(!muted&&audioSource){audioSource.pitch=pitch;audioSource.PlayOneShot(c);}}
    void CreatePlayer(){
        if(player)Destroy(player.gameObject);
        player=SpriteObj("NOVA // PLAYER",shipSprite,new Vector3(0,-7.15f,0),new Vector2(1.05f,1.25f),Color.white,10);
        playerGlow=Glow("Ship aura",player.position,.95f,new Color(.1f,.65f,1f,.28f),8);
        playerGlow.SetParent(player,true);
        engineFlame=SpriteObj("Engine flame",glowSprite,player.position+Vector3.down*.72f, new Vector2(.28f,.8f),new Color(.15f,.75f,1f,.9f),9,player);
    }
    void ResetGame(){
        ClearObjects();score=0;wave=1;lives=3;kills=0;baseHp=100;elapsed=0;spawnClock=.7f;fireClock=0;invuln=2;waveClock=0;combo=0;comboClock=0;shake=0;
        CreatePlayer();started=true;paused=false;gameOver=false;
    }
    void ClearObjects(){
        foreach(var b in bolts)if(b.t)Destroy(b.t.gameObject);foreach(var e in enemies)if(e.t)Destroy(e.t.gameObject);foreach(var p in particles)if(p.t)Destroy(p.t.gameObject);
        bolts.Clear();enemies.Clear();particles.Clear();
    }
    void Update(){
        float dt=Time.deltaTime;
        foreach(var s in stars)s.Tick(dt,Time.time);
        for(int i=0;i<scenery.Count;i++)if(scenery[i]){var p=scenery[i].position;p.y-=.08f*dt;if(p.y<-11)p.y=11;scenery[i].position=p;}
        if(Input.GetKeyDown(KeyCode.Escape)&&started&&!gameOver)paused=!paused;
        if(!started||gameOver||paused)return;
        elapsed+=dt;invuln-=dt;waveClock+=dt;comboClock-=dt;if(comboClock<=0)combo=0;
        if(waveClock>27f){wave++;waveClock=0;ShowWaveBurst();}
        MovePlayer(dt);HandleFire(dt);SpawnLogic(dt);UpdateBolts(dt);UpdateEnemies(dt);UpdateParticles(dt);
        shake=Mathf.MoveTowards(shake,0,dt*5f);
        if(cam)cam.transform.position=new Vector3(Random.Range(-shake,shake),Random.Range(-shake,shake),-20);
        FitBackground();
    }
    void MovePlayer(float dt){
        float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1f:0f)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1f:0f);
        float y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1f:0f)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1f:0f);
        Vector3 move=new Vector3(x,y,0).normalized*8.4f*dt;
        if(Input.GetMouseButton(1)){Vector3 m=cam.ScreenToWorldPoint(Input.mousePosition);player.position=Vector3.Lerp(player.position,new Vector3(m.x,m.y,0),Mathf.Min(1,13*dt));}
        else player.position+=move;
        player.position=new Vector3(Mathf.Clamp(player.position.x,XMIN+.55f,XMAX-.55f),Mathf.Clamp(player.position.y,YMIN+.55f,YMAX-1.1f),0);
        if(playerGlow)playerGlow.position=player.position;
        if(engineFlame)engineFlame.localScale=new Vector3(.22f,Random.Range(.55f,1.05f),1);
        if(invuln>0&&player){var r=player.GetComponent<SpriteRenderer>();r.enabled=Mathf.Sin(Time.time*24)>-.2f;}
        else if(player)player.GetComponent<SpriteRenderer>().enabled=true;
    }
    void HandleFire(float dt){
        fireClock-=dt;
        if((Input.GetKey(KeyCode.Space)||Input.GetMouseButton(0)||Input.GetKey(KeyCode.Z))&&fireClock<=0){
            FirePlayer();fireClock=Mathf.Max(.085f,.19f-wave*.006f);
        }
    }
    void FirePlayer(){
        Vector3 p=player.position;SpawnBolt(p+Vector3.up*.62f,false,15,1,0);
        SpawnBolt(p+Vector3.up*.38f+Vector3.left*.27f,false,14,1,0);
        SpawnBolt(p+Vector3.up*.38f+Vector3.right*.27f,false,14,1,0);
        Sfx(shotClip,Random.Range(.92f,1.08f));
        for(int i=0;i<3;i++)ParticleAt(p+Vector3.up*.45f,Color.cyan,.12f,1.3f);
    }
    void SpawnLogic(float dt){
        spawnClock-=dt;if(spawnClock>0)return;
        bool bossWave=wave%4==0;
        if(bossWave&&!HasBoss())SpawnEnemy(true);
        else if(!bossWave)SpawnEnemy(false);
        spawnClock=Mathf.Max(.30f,.92f-wave*.052f)*Random.Range(.68f,1.18f);
    }
    bool HasBoss(){foreach(var e in enemies)if(e.boss)return true;return false;}
    void SpawnEnemy(bool boss){
        int kind=boss?3:Random.Range(0,3);float x=Random.Range(-7.6f,7.6f);
        float size=boss?3.2f:Random.Range(.78f,1.08f);
        var t=SpriteObj(boss?"VOID LEVIATHAN":"Hostile craft",boss?bossSprite:enemySprite,new Vector3(x,10.8f,0),new Vector2(size,size*.9f),Color.white,5);
        Color glow=boss?new Color(1,.12f,.65f,.3f):new Color(1,.2f,.25f,.24f);
        Glow("Enemy aura",t.position,size*1.5f,glow,3,t);
        // Core and side lights
        var core=SpriteObj("Core",glowSprite,t.position,Vector2.one*(boss?.55f:.22f),boss?new Color(1,.4f,.8f):new Color(1,.8f,.35f),7,t);
        float hp=boss?95+wave*15: (kind==2?3:1)+(wave>5?1:0);
        enemies.Add(new Body{t=t,hp=hp,maxHp=hp,boss=boss,kind=kind,speed=boss?1.05f:Random.Range(2.15f,3.55f)+wave*.12f,fire=Random.Range(.65f,1.5f),phase=Random.value*6.28f});
        if(boss)Sfx(bossClip);
    }
    void SpawnBolt(Vector3 pos,bool hostile,float speed,int damage,int pattern){
        var t=SpriteObj(hostile?"Enemy plasma":"Photon lance",glowSprite,pos,hostile?new Vector2(.24f,.42f):new Vector2(.13f,.62f),
            hostile?new Color(1,.15f,.35f):new Color(.2f,.95f,1f),12);
        Glow("Bolt glow",pos,hostile?.55f:.38f,hostile?new Color(1,.05f,.22f,.45f):new Color(0,.75f,1,.35f),11,t);
        bolts.Add(new Bolt{t=t,speed=speed,hostile=hostile,damage=damage});
    }
    void UpdateBolts(float dt){
        for(int i=bolts.Count-1;i>=0;i--){
            Bolt b=bolts[i];if(!b.t){bolts.RemoveAt(i);continue;}
            b.t.position+=Vector3.up*(b.hostile?-b.speed:b.speed)*dt;
            if(b.t.position.y>11||b.t.position.y<-11){Destroy(b.t.gameObject);bolts.RemoveAt(i);continue;}
            if(!b.hostile){
                bool hit=false;
                for(int j=enemies.Count-1;j>=0;j--){Body e=enemies[j];if(e.t&&Vector2.Distance(b.t.position,e.t.position)<(e.boss?1.55f:.62f)){
                    e.hp-=1;Vector3 at=b.t.position;Destroy(b.t.gameObject);bolts.RemoveAt(i);hit=true;
                    for(int k=0;k<3;k++)ParticleAt(at,new Color(.25f,.85f,1),.1f,1.8f);
                    if(e.hp<=0)KillEnemy(j);break;
                }}if(hit)continue;
            }else if(player&&Vector2.Distance(b.t.position,player.position)<.58f&&invuln<=0){
                Vector3 at=player.position;Destroy(b.t.gameObject);bolts.RemoveAt(i);DamagePlayer();continue;
            }
        }
    }
    void UpdateEnemies(float dt){
        for(int i=enemies.Count-1;i>=0;i--){
            Body e=enemies[i];if(!e.t){enemies.RemoveAt(i);continue;}
            Vector3 p=e.t.position;p.y-=e.speed*dt;
            if(e.boss){p.x=Mathf.Sin(Time.time*.72f+e.phase)*5.5f;p.y=Mathf.Max(6.1f,p.y);}
            else p.x+=Mathf.Sin(Time.time*1.8f+e.phase)*.75f*dt;
            e.t.position=p;e.fire-=dt;
            if(e.fire<=0&&p.y<8.7f){
                if(e.boss){
                    for(int a=-2;a<=2;a++)SpawnBolt(p+Vector3.down*.55f+Vector3.right*(a*.22f),true,6.0f+Mathf.Abs(a)*.35f,1,0);
                    e.fire=.9f;
                }else{SpawnBolt(p+Vector3.down*.35f,true,4.3f+wave*.08f,1,0);e.fire=Random.Range(1.15f,2.1f);}
            }
            if(Vector2.Distance(p,player.position)<(e.boss?1.5f:.65f)&&invuln<=0){DamagePlayer();Destroy(e.t.gameObject);enemies.RemoveAt(i);}
            else if(!e.boss&&p.y<-10.5f){
                DamageBase(20);
                Destroy(e.t.gameObject);enemies.RemoveAt(i);
            }
        }
    }
    void KillEnemy(int i){
        Body e=enemies[i];Vector3 p=e.t.position;int value=e.boss?1200: (e.kind==2?80:35);
        combo++;comboClock=2.4f;score+=value*Mathf.Min(combo,8);kills++;
        Explode(p,e.boss?2.2f:.8f,e.boss?42:15);
        if(e.boss){score+=500;waveClock=0;ShowWaveBurst();}
        Destroy(e.t.gameObject);enemies.RemoveAt(i);Sfx(boomClip,e.boss?.65f:Random.Range(.85f,1.2f));shake=e.boss?.55f:.18f;
    }
    void DamageBase(int amount){
        baseHp=Mathf.Max(0,baseHp-amount);
        shake=.32f;Sfx(hitClip);
        for(int i=0;i<10;i++)ParticleAt(new Vector3(Random.Range(-7f,7f),-8.9f,0),new Color(1,.28f,.18f),.12f,2.2f);
        CheckGameOver();
    }
    void DamagePlayer(){
        lives--;baseHp=Mathf.Max(0,baseHp-15);invuln=1.7f;shake=.48f;Sfx(hitClip);Explode(player.position,.7f,18);
        CheckGameOver();
    }
    void CheckGameOver(){
        if(lives<=0||baseHp<=0){
            gameOver=true;started=false;
            if(score>best){best=score;PlayerPrefs.SetInt("STARFALL_BEST",best);PlayerPrefs.Save();}
        }
    }
    void Explode(Vector3 pos,float size,int count){
        ParticleAt(pos,new Color(1,.55f,.2f,.85f),size*1.7f,.01f,Vector3.zero);
        for(int i=0;i<count;i++){float a=Random.value*Mathf.PI*2;float sp=Random.Range(1.1f,5.8f)*size;
            Color c=Color.Lerp(new Color(1,.2f,.08f),new Color(.2f,.85f,1),Random.value);
            ParticleAt(pos,c,Random.Range(.08f,.24f),sp,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0));}
    }
    void ParticleAt(Vector3 pos,Color c,float size,float speed){float a=Random.value*6.28f;ParticleAt(pos,c,size,speed,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0));}
    void ParticleAt(Vector3 pos,Color c,float size,float speed,Vector3 dir){
        var t=SpriteObj("Spark",glowSprite,pos,Vector2.one*size,c,20);
        particles.Add(new Particle{t=t,velocity=dir.normalized*speed,life=Random.Range(.22f,.55f),maxLife=.55f,size=size,color=c});
    }
    void UpdateParticles(float dt){
        for(int i=particles.Count-1;i>=0;i--){Particle p=particles[i];if(!p.t){particles.RemoveAt(i);continue;}
            p.life-=dt;p.t.position+=p.velocity*dt;p.velocity*=Mathf.Pow(.08f,dt);float k=Mathf.Clamp01(p.life/p.maxLife);
            p.t.localScale=Vector3.one*p.size*k;var r=p.t.GetComponent<SpriteRenderer>();if(r)r.color=new Color(p.color.r,p.color.g,p.color.b,k);
            if(p.life<=0){Destroy(p.t.gameObject);particles.RemoveAt(i);}
        }
    }
    void ShowWaveBurst(){for(int i=0;i<32;i++)ParticleAt(new Vector3(Random.Range(-7f,7f),Random.Range(-7f,8f),0),new Color(.2f,.7f,1),.08f,Random.Range(1f,3f));}
    void OnGUI(){
        InitStyles();float s=Mathf.Min(Screen.width/1100f,Screen.height/720f);s=Mathf.Max(.55f,s);
        Matrix4x4 old=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));float w=Screen.width/s,h=Screen.height/s;
        DrawHud(w);
        if(!started&&!gameOver)DrawTitle(w,h);
        if(paused&&started)DrawPause(w,h);
        if(gameOver)DrawGameOver(w,h);
        GUI.matrix=old;
    }
    void InitStyles(){
        if(title!=null)return;
        title=new GUIStyle(GUI.skin.label){fontSize=66,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};title.normal.textColor=new Color(.35f,.9f,1);
        sub=new GUIStyle(GUI.skin.label){fontSize=19,alignment=TextAnchor.MiddleCenter};sub.normal.textColor=new Color(.7f,.84f,1);
        hud=new GUIStyle(GUI.skin.label){fontSize=20,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};hud.normal.textColor=Color.white;
        tiny=new GUIStyle(hud){fontSize=13};tiny.normal.textColor=new Color(.55f,.75f,.95f);
        big=new GUIStyle(hud){fontSize=29};big.normal.textColor=new Color(.4f,.9f,1);
        button=new GUIStyle(GUI.skin.button){fontSize=20,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
    }
    void DrawHud(float w){
        GUI.color=new Color(.02f,.04f,.12f,.72f);GUI.Box(new Rect(18,16,w-36,62),"");GUI.color=Color.white;
        GUI.Label(new Rect(30,25,260,35),"✦  STARFALL  /  DEEP SPACE",tiny);
        GUI.Label(new Rect(w/2-180,22,360,40),"SCORE  "+score.ToString("N0")+"     WAVE  "+wave,hud);
        GUI.Label(new Rect(w-240,23,210,38),"◆  "+new string('♥',Mathf.Max(0,lives)),hud);
        GUI.Label(new Rect(30,76,220,24),"BEST  "+best.ToString("N0"),tiny);
        float hpW=220f;
        GUI.Label(new Rect(30,101,75,20),"BASE HP",tiny);
        GUI.color=new Color(.02f,.04f,.12f,.9f);GUI.Box(new Rect(104,103,hpW,14),"");
        GUI.color=baseHp>35?new Color(.15f,.9f,.62f):new Color(1f,.2f,.22f);
        GUI.Box(new Rect(106,105,(hpW-4)*Mathf.Clamp01(baseHp/100f),10),"");
        GUI.color=Color.white;
        GUI.Label(new Rect(330,98,55,22),baseHp+"%",tiny);
        if(combo>1)GUI.Label(new Rect(w/2-110,75,220,28),"COMBO  x"+Mathf.Min(combo,8),tiny);
        if(HasBoss()){
            Body boss=null;foreach(var e in enemies)if(e.boss){boss=e;break;}
            if(boss!=null){float bw=Mathf.Min(560,w*.62f);GUI.color=new Color(.05f,.04f,.12f,.9f);GUI.Box(new Rect((w-bw)/2,112,bw,23),"");GUI.color=new Color(.95f,.16f,.55f);GUI.Box(new Rect((w-bw)/2+3,115,(bw-6)*Mathf.Clamp01(boss.hp/boss.maxHp),17),"");GUI.color=Color.white;GUI.Label(new Rect((w-bw)/2,135,bw,25),"VOID LEVIATHAN",tiny);}
        }
        GUI.color=Color.white;
    }
    void Panel(float x,float y,float ww,float hh){GUI.color=new Color(.015f,.025f,.09f,.94f);GUI.Box(new Rect(x,y,ww,hh),"");GUI.color=new Color(.2f,.75f,1,.75f);GUI.Box(new Rect(x,y,ww,2),"");GUI.color=Color.white;}
    void DrawTitle(float w,float h){
        float ww=Mathf.Min(650,w-50),x=(w-ww)/2,y=h*.5f-205;Panel(x,y,ww,410);
        GUI.Label(new Rect(x+20,y+22,ww-40,90),"STARFALL",title);
        GUI.Label(new Rect(x+20,y+112,ww-40,35),"THE LAST LIGHT OF THE GALAXY",sub);
        GUI.Label(new Rect(x+35,y+174,ww-70,30),"우주를 지키고, 끝없이 몰려오는 적을 격파하라.",sub);
        GUI.Label(new Rect(x+35,y+210,ww-70,30),"이동  WASD / 방향키     발사  SPACE / Z",tiny);
        if(GUI.Button(new Rect(w/2-135,y+275,270,62),"MISSION START",button))ResetGame();
        GUI.Label(new Rect(x+20,y+350,ww-40,25),"BOSS EVERY 4 WAVES     •     BEST  "+best.ToString("N0"),tiny);
    }
    void DrawPause(float w,float h){
        GUI.color=new Color(0,0,0,.58f);GUI.Box(new Rect(0,0,w,h),"");GUI.color=Color.white;
        Panel(w/2-190,h/2-110,380,220);GUI.Label(new Rect(w/2-170,h/2-82,340,55),"PAUSED",big);
        if(GUI.Button(new Rect(w/2-115,h/2+5,230,52),"RESUME",button))paused=false;
        if(GUI.Button(new Rect(w/2-115,h/2+65,230,38),"RESTART",tiny))ResetGame();
    }
    void DrawGameOver(float w,float h){
        GUI.color=new Color(0,0,0,.68f);GUI.Box(new Rect(0,0,w,h),"");GUI.color=Color.white;
        Panel(w/2-260,h/2-175,520,350);GUI.Label(new Rect(w/2-240,h/2-145,480,80),"MISSION FAILED",title);
        GUI.Label(new Rect(w/2-220,h/2-50,440,40),"FINAL SCORE   "+score.ToString("N0"),hud);
        GUI.Label(new Rect(w/2-220,h/2-12,440,32),"BEST SCORE   "+best.ToString("N0"),sub);
        if(GUI.Button(new Rect(w/2-135,h/2+55,270,58),"PLAY AGAIN",button))ResetGame();
        if(GUI.Button(new Rect(w/2-135,h/2+120,270,38),"MAIN MENU",tiny)){gameOver=false;started=false;ClearObjects();CreatePlayer();}
    }
}
