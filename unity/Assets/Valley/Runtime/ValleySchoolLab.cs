using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        internal bool schoolRange;
        internal int schoolFilter;
        internal SchoolLook PracticeKit(int slot){
            var rules=SchoolRules.Current;
            if(!schoolRange&&(animationTest||UnityEngine.Random.value>=rules.newShare))return null;
            if(schoolRange&&(schoolFilter==1||schoolFilter==3&&slot%2==0||
                schoolFilter==0&&UnityEngine.Random.value>=rules.newShare))return null;
            var a=rules.Draw(ValleyCharacterDemo.NextKitSeed(),rules.storiesThrough);
            if(!schoolRange)return a;
            switch(schoolFilter){
                case 4:case 5:a.rabbit=schoolFilter==4;break;
                case 6:case 7:
                    a.hood=schoolFilter==7;
                    if(a.hood)a.helmet=0;
                    a.top%=rules.dyes[a.hood?1:0].Length;
                    break;
                case 8:a.torso=2;break;
                case 9:a.pads=3;break;
            }
            return a;
        }
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal bool SchoolIK=>armed&&!Fallen&&!Swimming&&State!=MatchState.Interrupted;
    }
    public sealed class ValleySchoolLab:MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            if(!Application.isBatchMode&&(Debug.isDebugBuild||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--valley-school-lab")>=0))new GameObject("Kit inspector").AddComponent<ValleySchoolLab>();
        }
        bool show;
        static readonly string[] modes={"Weighted","Legacy","New","Alternating","Rabbit","Bear","Tee","Hoodie","Books","All pads"};
        int mode;
        void Spawn(){
            player.SetAnimationDemo(false);
            player.schoolRange=true;
            player.schoolFilter=mode;
            player.SetAnimationDemo(true,true);
        }
        ValleyPlayer player;
        ValleyCharacterDemo npc;
        const string Snapshot="valley.dev.school.1";
        void Update(){
            if(Input.GetKeyDown(KeyCode.F8))show=!show;
            if(!show)return;
            if(!player)player=FindAnyObjectByType<ValleyPlayer>();
            if(!player||!player.PlaybackStarted)return;
            if(Input.GetKeyDown(KeyCode.F10)){mode=(mode+1)%modes.Length;Spawn();}
            if(Input.GetKeyDown(KeyCode.F9)&&Input.GetKey(KeyCode.LeftShift)){
                player.SetAnimationDemo(false);
                player.schoolRange=false;player.schoolFilter=0;
            }
            if(!npc||npc.Fallen||!npc.gameObject.activeInHierarchy||Input.GetKeyDown(KeyCode.F9)){
                npc=null;
                float best=float.MaxValue;
                void Consider(ValleyCharacterDemo[] list){
                    foreach(var n in list){
                        if(!n||n.Fallen||n.look==null)continue;
                        float d=(n.Position-player.transform.position).sqrMagnitude;
                        if(d<best){best=d;npc=n;}
                    }
                }
                Consider(player.attendants);Consider(player.rivals);
            }
            var rules=SchoolRules.Current;

            if(!npc||npc.Fallen)return;
            if(Input.GetKeyDown(KeyCode.F7)){
                var fixtures=FindObjectsByType<ValleyFixture>();
                foreach(var car in fixtures){
                    if(car.kind!="carBody"||Vector3.Distance(car.transform.position,npc.Position)>3)continue;
                    foreach(var door in fixtures)if(door.EntryClear&&npc.BoardPassenger(car,door))return;
                }
            }
            bool adjust=Input.GetKey(KeyCode.LeftShift);
            var a=npc.look;
            if(Input.GetKeyDown(KeyCode.F11)){
                PlayerPrefs.SetString(Snapshot,JsonUtility.ToJson(a));
                PlayerPrefs.Save();
            }
            if(Input.GetKeyDown(KeyCode.F12)&&PlayerPrefs.HasKey(Snapshot)){
                var restored=JsonUtility.FromJson<SchoolLook>(PlayerPrefs.GetString(Snapshot));
                if(restored?.hp?.Length==7)npc.Dress(restored);
                return;
            }
            if(!adjust&&Input.GetKeyDown(KeyCode.Keypad0)){a.Reset();npc.Dress(a);}
            for(int i=0;i<7;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1+i))&&a.Worn(i))
                npc.Protect(i,adjust?rules.armor[i].capacity*.25f/(rules.armor[i].cost*Mathf.Max(.001f,rules.armor[i].rate)):100000,npc.plates[i].bounds.center);
            if(adjust){
                if(Input.GetKeyDown(KeyCode.Keypad8)){a.torso=(a.torso+1)%3;npc.Dress(a);}
                if(Input.GetKeyDown(KeyCode.Keypad9)){a.pads=(a.pads+1)%4;npc.Dress(a);}
                if(Input.GetKeyDown(KeyCode.Keypad0)){a.helmet=0;npc.Dress(a);}
                if(Input.GetKeyDown(KeyCode.KeypadPlus)){a.front=(a.front+1)%rules.covers.Length;npc.Dress(a);}
                if(Input.GetKeyDown(KeyCode.KeypadMinus)){a.back=(a.back+1)%rules.covers.Length;npc.Dress(a);}
                return;
            }
            if(Input.GetKeyDown(KeyCode.Keypad8))npc.Dress(rules.Draw(ValleyCharacterDemo.NextKitSeed(),rules.storiesThrough));
            if(Input.GetKeyDown(KeyCode.Keypad9)){
                a.helmet=a.helmet%8+1;a.hood=false;a.top%=rules.dyes[0].Length;
                a.pads=3;a.torso=2;a.front=(a.front+1)%rules.covers.Length;
                if(a.front==0)a.back=(a.back+1)%rules.covers.Length;
                a.Reset();npc.Dress(a);
            }
        }
        void OnGUI(){
            if(!show||!player)return;
            var saved=GUI.skin.font;
            var matrix=GUI.matrix;
            try{
                TapeOsd.Jitter();
                GUI.skin.font=Resources.Load<Font>("ValleyTape/Tape");
                LabOverlay();
            }finally{GUI.skin.font=saved;GUI.matrix=matrix;}
        }
        void LabOverlay(){
            if(!show||!player)return;
            GUI.depth=-200;
            GUILayout.BeginArea(new Rect(12,70,475,430),GUI.skin.box);
            GUILayout.Label($"F7 Board   F8 Kit   F9 Nearest   F10 Range {modes[mode]}   Shift F9 Stop");
            GUILayout.Label("F11 Save   F12 Load   Num 0 Restore   1-7 Break");
            GUILayout.Label("Num 8 Random   9 Cycle helmets / covers");
            GUILayout.Label("Shift Num 0 No hat   1-7 Wear   8 Torso   9 Pads   +/- Covers");
            if(npc&&npc.look!=null){
                var a=npc.look;
                GUILayout.Label($"ID {npc.GetEntityId()}   State {npc.State}   IK {npc.SchoolIK}   FPS {1/Mathf.Max(.001f,Time.smoothDeltaTime):F0}");
                GUILayout.Label($"{(a.rabbit?"Rabbit":"Bear")}   {(a.hood?"Hood":"Tee")} {a.top}   Pants {a.pants}/{a.bottom}   Point {npc.lastContact}");
                GUILayout.Label($"Seed {a.seed}   HP {npc.Health}   Hat {a.helmet}   Books {a.front}/{a.back}");
                GUILayout.Label($"Hit {npc.lastSlot}   Raw {npc.lastDamage:F2}   Saved {npc.lastSaved:F2}   Net {npc.lastDamage-npc.lastSaved:F2}");
                for(int i=0;i<7;i++)if(a.Worn(i)&&npc.plates[i]){
                    string line=$"{i+1} {SchoolRules.Current.armor[i].part}   {a.hp[i]:F2}/{SchoolRules.Current.armor[i].capacity}   stage {a.Stage(i)}";
                    GUILayout.Label(line);


                }
            }
            GUILayout.EndArea();
            if(!npc||npc.look==null)return;
            for(int i=0;i<7;i++)if(npc.plates[i]){
                var p=player.view.WorldToScreenPoint(npc.plates[i].bounds.center);
                if(p.z<=0)continue;
                var prev=GUI.color;
                GUI.color=npc.look.hp[i]==0?Color.red:npc.look.hp[i]<SchoolRules.Current.armor[i].capacity?Color.yellow:Color.green;
                GUI.Box(new Rect(p.x-10,Screen.height-p.y-10,20,20),(i+1).ToString());
                GUI.color=prev;
            }
        }
        void OnDrawGizmos(){
            if(!show||!npc)return;
            foreach(var c in npc.plates)if(c){
                int stage=npc.look.Stage(npc.SlotOf(c));
                Gizmos.color=stage==4?Color.red:stage==0?Color.green:Color.yellow;Gizmos.matrix=c.transform.localToWorldMatrix;
                if(c is MeshCollider m)Gizmos.DrawWireMesh(m.sharedMesh);
                if(c is BoxCollider b)Gizmos.DrawWireCube(b.center,b.size);
            }
            Gizmos.matrix=Matrix4x4.identity;
            Gizmos.color=Color.red;Gizmos.DrawSphere(npc.lastContact,.02f);
        }
    }
}
