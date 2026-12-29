using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal int RemoteSignals;
        internal void ClearContact(){
            opponent=null;memory=0;observedVelocity=Vector3.zero;tankTarget=null;selectedPlayer=false;recogniseAt=0;
            seenInPerson=observedAt=-100;nextScan=0;lastSeen=Position;tagPhase=0;
        }
        internal void SwitchChaser(bool rabbit){
            if(Rabbit==rabbit)return;
            Rabbit=rabbit;
            if(look!=null){look.rabbit=rabbit;look.Reset();Dress(look);}
        }
        internal void ZoneLoss(){
            if(Health<=0||Fallen)return;
            healthExact=Mathf.Max(0,healthExact-12);
            if(Health<=0)Fall(Position+Vector3.up*.6f,patrolVelocity);
        }
        internal bool Sharpshooter=>patrolEagle!=null&&ValleyEquipment.IsSniper(patrolEagle.field);
        internal float taskRange=.75f;
        bool directedScope;
        internal Vector3 watchArea;
        internal void ScanObjective(float dt){
            // Face the assigned approach. Sweep on an independent period so
            // defenders never rotate together or aim through an unseen target.
            var d=Vector3.ProjectOnPlane(watchArea-Position,Vector3.up);
            if(d.sqrMagnitude<1)d=body.forward;
            var yaw=Sharpshooter?Mathf.Sin(Time.time*.42f+rosterOrder)*18:Mathf.Sin(Time.time*.28f+rosterOrder)*86;
            body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(d)*Quaternion.Euler(0,yaw,0),dt*53);
        }
        internal bool LookoutSight(Vector3 at,Vector3 target){
            var from=at+Vector3.up*.92f;
            var direction=target+Vector3.up*.81f-from;
            int count=FullSight(from,direction,guide.interactionMask,out var hits);
            for(int j=0;j<count;j++){
                var hit=hits[j].collider;
                if(hit.GetComponentInParent<ValleyPlayer>()||hit.GetComponentInParent<ValleyCharacterDemo>()||IsPane(hit))continue;
                return false;
            }
            return true;
        }
        internal bool AtLookout=>directedScope&&overwatch&&DistanceXZ(Position,perch)<1.6f&&Mathf.Abs(Position.y-perch.y)<1.4f;
        internal bool WindowWatch(Vector3 goal,out Vector3 perchPoint){
            perchPoint=default;
            var f=guide.field;
            if(f?.steps==null||Swimming)return false;
            int selected=-1;
            float best=88;
            for(int i=17;i<f.steps.Length/3;i+=18){
                var landing=f.Tread(i);
                float h=landing.y-goal.y;
                if(h<1.4f||Mathf.Abs(landing.y-Position.y)>16)continue;
                float gap=DistanceXZ(landing,Position);
                if(gap>36||DistanceXZ(landing,goal)>93)continue;
                float value=gap*.63f+DistanceXZ(landing,goal)*.4f-Mathf.Min(7,h*.5f);
                if(value<best){selected=i;best=value;}
            }
            if(selected<0)return false;
            var at=f.Tread(selected);
            var dir=Vector3.ProjectOnPlane(goal-at,Vector3.up).normalized;
            for(int i=0;i<9;i++){
                var sample=at+Quaternion.Euler(0,(i%3-1)*38,0)*dir*(6-(i/3)*2);
                if(!GroundBelow(sample+Vector3.up*.5f,.95f,out var hit)||hit.normal.y<.87f||
                  !hit.collider.TryGetComponent<ValleySurface>(out var material)||material.bank is not ("indoorStone" or "indoorWood"))continue;
                var p=hit.point;
                if(Physics.CheckCapsule(p+Vector3.up*.28f,p+Vector3.up*1.14f,.235f,guide.interactionMask,QueryTriggerInteraction.Ignore))continue;
                if(!LookoutSight(p,goal))continue;
                perchPoint=p;return true;
            }
            return false;
        }
        internal void Order(Vector3 goal,BattleDuty role,float arrive){
            taskRange=arrive;
            if(GuardSlot>=0)GuardSlot=-1;
            raidGoal=goal;
            holdSector=role is BattleDuty.Defend or BattleDuty.Sniper or BattleDuty.Evade;
            retake=role is BattleDuty.Reinforce or BattleDuty.Carrier or BattleDuty.Intercept or BattleDuty.Escort;
            directedScope=role==BattleDuty.Sniper;
            if(!directedScope)overwatch=false;
            if(role==BattleDuty.Sniper){
                perch=goal;overwatch=true;postUntil=Time.time+6;
            }
            if(role is BattleDuty.Carrier or BattleDuty.Evade or BattleDuty.Sniper or BattleDuty.Retreat or BattleDuty.Resupply)roomUntil=0;
        }
        float calmTime,calmAngle;
        Quaternion calmLeft,calmRight,calmHead,calmGun;
        Vector3 calmBar,calmOrigin,calmWeapon;
        internal void HoldAtEnd(float dt){
            if(Fallen||!body||Health<=0||joints==null||armor||patrolBike||Swimming)return;
            patrolVelocity=Vector3.MoveTowards(patrolVelocity,Vector3.zero,dt*5);
            // Rotate both shoulder chains and the prop about their shared axis. Descendant
            // wrist and digit anchors then preserve their complete grip without firing AI.
            var weapon=FieldGun;
            bool held=weapon&&weapon.gameObject.activeInHierarchy;
            if(calmTime<=0){
                calmHead=joints[5].localRotation;
                calmLeft=joints[6].rotation;calmRight=joints[12].rotation;
                calmOrigin=joints[6].position;
                calmBar=(joints[12].position-calmOrigin).normalized;
                if(Vector3.Dot(calmBar,body.right)<0)calmBar=-calmBar;
                if(held){
                    calmGun=weapon.rotation;calmWeapon=weapon.position;
                    float height=Vector3.Dot(calmOrigin-body.position,body.up);
                    float pitch=Mathf.Asin(Mathf.Clamp(Vector3.Dot(weapon.forward,body.up),-1,1))*Mathf.Rad2Deg;
                    float reach=height<.32f?0:height<.57f?10:28;
                    calmAngle=Mathf.Clamp(35+pitch,0,reach);
                }
            }
            calmTime+=Mathf.Min(.08f,dt);
            float w=Mathf.SmoothStep(0,1,(calmTime-.035f*(MatchSlot%6))*.86f);
            float breath=w*Mathf.Sin(calmTime*2.14f+MatchSlot*1.93f);
            joints[5].localRotation=calmHead*Quaternion.Euler(1.35f*w+1.13f*breath,1.8f*breath,0);
            if(!held||calmAngle<.1f||calmBar.sqrMagnitude<.5f)return;
            var turn=Quaternion.AngleAxis(calmAngle*w+.67f*breath,calmBar);
            joints[6].rotation=turn*calmLeft;
            joints[12].rotation=turn*calmRight;
            weapon.SetPositionAndRotation(calmOrigin+turn*(calmWeapon-calmOrigin),turn*calmGun);
        }
        // Peripheral motion is only a cue. The firing path still requires an
        // unobstructed target through CanSee, including the frame of firing.
        // Team reports update the last known area, not visual confirmation.
        // A candidate behind smoke or a bystander cannot use that time
        // to complete the recognition delay before stepping into view.
        float seenInPerson=-100;
        bool RecognisedContact=>Time.time-seenInPerson<=.65f&&Time.time>=recogniseAt;
        internal bool ConfirmContact(){
            if(!guide.Teams||!guide.StrategicView.Managed||arena)return true;
            float now=Time.time;
            if(now-seenInPerson>.65f){
                int level=guide.StrategicView.Rules.difficulty;
                recogniseAt=now+(level==0?.38f:level==2?.13f:.23f);
            }
            seenInPerson=now;
            return true;
        }
        internal bool ReadyToShoot(Vector3 origin,Vector3 point){
            if(!guide.Teams||!guide.StrategicView.Managed||arena)return true;
            directChecks++;
            bool valid=opponent?opponent.Health>0&&!opponent.Fallen&&guide.StrategicView.Enemies(this,opponent):
                selectedPlayer&&!guide.Staging&&guide.Health>0&&!guide.Allied(this);
            bool clear=valid&&guide.StrategicView.MayAttack(this)&&RecognisedContact&&
                InField(point-origin)&&!ValleyHouseArmor.Obscured(origin,point)&&
                (SightLine(origin,point,out _)||tankTarget&&
                 Physics.Linecast(origin,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                 hit.collider.GetComponentInParent<ValleyFixture>()==tankTarget);
            if(!clear)blockedTriggers++;
            return clear;
        }
        internal float DifficultyDrift(float amount){
            if(!guide.Teams||!guide.StrategicView.Managed||arena)return amount;
            int level=guide.StrategicView.Rules.difficulty;
            return amount*(level==0?1.45f:level==2?.76f:1);
        }
        internal bool InField(Vector3 delta){
            if(!guide.Teams||!guide.StrategicView.Managed||arena)return true;
            if(delta.sqrMagnitude<6.25f&&Time.time-seenInPerson<=.65f)return true;
            var f=armor?armor.transform.forward:patrolBike?patrolBike.Forward:body.forward;
            delta.y=0;f.y=0;
            float cone=Time.time-observedAt<1.4f?.08f:Sharpshooter?.55f:.31f;
            return Vector3.Dot(f,delta)>cone*Mathf.Sqrt(f.sqrMagnitude*delta.sqrMagnitude);
        }
    }

    public sealed partial class ValleyStrategicView {
        internal bool HoldActor(ValleyCharacterDemo actor){
            if(!Managed)return false;
            if(resultLocked)actor.HoldAtEnd(Time.unscaledDeltaTime);
            return !MatchLive||aiStopped&&actor!=inspectingRider||Member(actor)?.removed==true;
        }
        int FormationWave(int memberIndex)=>Mathf.Max(0,memberIndex-1)/Mathf.Max(1,Rules.teams);
        void AdvanceOrders(){
            if(aiStopped||Rules.Players==0||roundTime<nextStrategy)return;
            nextStrategy=roundTime+.09f;
            int budget=2;
            for(int i=0;i<Rules.Players&&budget>0;i++){
                int slot=1+orderCursor++%Rules.Players;
                var m=members[slot];
                if(m.nextOrder>roundTime||!Alive(slot))continue;
                var unit=Actor(slot);
                ObserveApproach(m,unit);
                var goal=ChooseOrder(m,unit,out float range);
                bool routed=ViaStreet(unit,m,ref goal,ref range);
                // A reconnaissance post is a waypoint, not a reason to park a
                // working bicycle. Cargo, capture and indoor duties still dismount.
                unit.CyclingLeg=routed||(unit.patrolBike&&objectives.Count>1&&
                    (Rules.mode is BattleKind.TeamDeathmatch or BattleKind.VehicleWarfare)&&
                    (m.duty is BattleDuty.Search or BattleDuty.Patrol));
                unit.Order(goal,routed?BattleDuty.Patrol:m.duty,range);
                m.duty=DrivingDuty(unit,m.duty);
                m.nextOrder=roundTime+(routed&&unit.patrolBike?.69f+.047f*(slot%4):routed?1.3f+.11f*(slot%4):m.duty is BattleDuty.Intercept or BattleDuty.Evade or BattleDuty.Escort?.64f:
                    2.55f+.21f*(FormationWave(slot)%6));
                budget--;
            }
        }
        Vector3 FlankPoint(BattleMember m,BattlePost post,Vector3 from,out float range){
            float extent=post.interiorRadius>0?post.interiorRadius:post.radius;
            range=Mathf.Clamp(extent*.32f,.65f,3.6f);
            if((from-post.point).sqrMagnitude>52*52)return post.point;
            if(EligiblePost(post,from))return from;
            // Fixed slot angle avoids retarget jitter. Reject an outlook through a
            // wall even when its ground height and 2D ellipse both look suitable.
            float yaw=m.index*137.508f;
            for(int k=0;k<3;k++){
                var d=Quaternion.Euler(0,yaw+120*k,0)*layout.North;
                if(!Survey(post.point+d*(extent*.52f),out var pad)||!EligiblePost(post,pad)||
                    player.world.Map.UnsafeBank(pad)||player.world.Map.RiverAbove(pad+Vector3.up*.18f)||
                    Physics.CheckCapsule(pad+Vector3.up*.28f,pad+Vector3.up*1.14f,.235f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                range=Mathf.Min(1.12f,range);return pad;
            }
            range=.55f;return post.point;
        }
        int SweepSector(BattleMember m,Vector3 at, bool mounted){
            if(mounted&&objectives.Count>1&&(Rules.mode is BattleKind.TeamDeathmatch or BattleKind.VehicleWarfare)){
                // Scout the approaches between both public HQs. Use the same
                // overt landmarks for both sides, never a hidden enemy position.
                if(m.searchSite>=0&&!(m.searchUntil>0&&roundTime>=m.searchUntil)&&
                    Vector3.ProjectOnPlane(at-objectives[m.searchSite].point,Vector3.up).sqrMagnitude>100)
                    return m.searchSite;
                var home=basesByTeam[m.team].point;
                var away=basesByTeam[(m.team+1)%sides.Length].point;
                float span=Mathf.Max(1,Vector3.Distance(home,away));
                var front=Vector3.Lerp(home,away,.55f+.09f*(FormationWave(m.index)%3));
                int next=-1;
                float best=float.PositiveInfinity;
                for(int i=0;i<objectives.Count;i++){
                    if(i==m.searchSite||objectives[i].disabled)continue;
                    int assigned=0;
                    foreach(var other in members)if(other.team==m.team&&!other.dead&&!other.removed&&other.searchSite==i)assigned++;
                    var point=objectives[i].point;
                    float score=Vector3.Distance(point,front)+.37f*Vector3.Distance(at,point)+span*.14f*assigned+
                        (m.bypassSite==i&&m.bypassUntil>roundTime?span:0);
                    if(score<best){best=score;next=i;}
                }
                if(next>=0){
                    m.searchSite=next;m.searchUntil=0;
                    return next;
                }
            }
            // Stick with a route across long maps. A 17-second global retarget
            // made patrols reverse before reaching their assigned neighbourhood.
            int count=objectives.Count;
            if(m.searchSite<0){
                int wave=FormationWave(m.index);
                m.searchSite=(count/2+((wave+1)/2)*(wave%2==0?1:-1)+count*40)%count;
                m.searchUntil=0;
            }
            if(m.searchUntil>0&&roundTime>=m.searchUntil){
                // Split each squad into both directions, including teams
                // whose members all have even or all have odd roster indices.
                m.searchSite=(m.searchSite+count+((FormationWave(m.index)+m.team)%2==0?1:-1))%count;
                m.searchUntil=0;
            }
            if(m.searchUntil<=0&&(at-objectives[m.searchSite].point).sqrMagnitude<15*15)
                m.searchUntil=roundTime+6+FormationWave(m.index)%6;
            return m.searchSite;
        }
        bool SafeZonePad(Vector3 request,out Vector3 at){
            at=default;
            if(!layout.Contains(request)||Rules.shrink&&Vector3.ProjectOnPlane(request-zoneCentre,Vector3.up).sqrMagnitude>
                boundaryRadius*boundaryRadius*.88f||!Survey(request,out at))return false;
            return player.world.Map.Walkable(at)&&!player.world.Map.UnsafeBank(at)&&
                !player.world.Map.RiverAbove(at+Vector3.up*.18f)&&
                !Physics.CheckCapsule(at+Vector3.up*.33f,at+Vector3.up*1.19f,.24f,player.interactionMask,QueryTriggerInteraction.Ignore);
        }
        Vector3 RingApproach(BattleMember member){
            // Don't target one shared peg in the final circle.
            var lane=Quaternion.Euler(0,member.index*137.508f,0)*layout.North;
            return SafeZonePad(zoneCentre+lane*(4+member.index%5),out var at)?at:zoneCentre;
        }
        Vector3 ChooseOrder(BattleMember m,ValleyCharacterDemo unit,out float range){
            var at=unit.Position;
            range=.56f;
            var side=m.team;
            var home=basesByTeam[side].point;
            int previous=m.task;
            m.task=-1;
            if(m.item>=0){m.duty=BattleDuty.Carrier;return home;}
            if(Rules.mode!=BattleKind.Tag&&unit.Rally(side,out var pack,out var need)){
                m.duty=need;range=.83f;return pack;
            }
            if(Rules.mode==BattleKind.Escort){
                var obj=cargo[0].position;
                m.duty=side==0?BattleDuty.Escort:BattleDuty.Intercept;
                range=unit.armor?1.7f:1.1f;
                // Leave the push lane open. Attackers cover the rear quarter,
                // defenders intercept ahead. Keep heavier hulls on the flanks.
                int wave=FormationWave(m.index);
                var along=escortGoal<escortRoute.Length?Vector3.ProjectOnPlane(escortRoute[escortGoal]-obj,Vector3.up).normalized:layout.North;
                if(along.sqrMagnitude<.1f)along=layout.North;
                var across=Vector3.Cross(Vector3.up,along)*(wave%2==0?1:-1);
                float width=unit.armor?5.6f:unit.patrolBike?4.4f:2.4f;
                for(int i=0;i<3;i++){
                    float rear=(wave/2%3)*1.25f+1.25f;
                    var candidate=obj+across*width*(i==1?-1:1)+along*(side==0?-rear:rear)*(i==2?-.5f:1);
                    if(!Survey(candidate,out var escort)||Mathf.Abs(escort.y-obj.y)>1.7f||
                        !player.world.Map.Walkable(escort)||player.world.Map.RiverAbove(escort+Vector3.up*.12f)||
                        ClosedToControl(obj+Vector3.up*.72f,escort+Vector3.up*.8f))continue;
                    return escort;
                }
                range=unit.armor?5:2.8f;return obj;
            }
            if(Rules.mode==BattleKind.Tag||Rules.mode==BattleKind.LastStanding){
                var toCentre=Vector3.ProjectOnPlane(zoneCentre-at,Vector3.up);
                if(Rules.shrink&&toCentre.sqrMagnitude>boundaryRadius*boundaryRadius*.74f){
                    m.duty=BattleDuty.Retreat;return RingApproach(m);
                }
                if(Rules.mode==BattleKind.Tag){
                    Vector3 contact=default;
                    float best=38*38;
                    for(int j=0;j<members.Length;j++){
                        if(members[j].team==side||!Alive(j))continue;
                        var dir=Where(j)-at;
                        if(dir.sqrMagnitude>=best||!unit.InField(dir)||
                            ClosedToControl(at+Vector3.up*.77f,at+dir+Vector3.up*.7f))continue;
                        best=dir.sqrMagnitude;contact=dir;
                    }
                    if(best<38*38){
                        if(side==0){m.duty=BattleDuty.Intercept;return at+contact;}
                        m.duty=BattleDuty.Evade;
                        if(best<11*11&&(best>=6*6||!TagTool(m,true)))TagTool(m,false);
                        // Do not evade through an active boundary. Keep the
                        // search bounded rather than probing 129 spawn rays.
                        var away=Vector3.ProjectOnPlane(-contact,Vector3.up).normalized;
                        for(int turn=0;turn<4;turn++){
                            float angle=turn==0?0:turn==3?92:turn==1?47:-47;
                            if((m.index&1)==1)angle=-angle;
                            var candidate=at+Quaternion.Euler(0,angle,0)*away*(turn==3?6:12);
                            if(SafeZonePad(candidate,out var safe))return safe;
                        }
                        return RingApproach(m);
                    }
                }
            }
            if(Rules.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt){
                bool flags=Rules.mode==BattleKind.CaptureTheFlag;
                // Keep a small rear guard. Assign the same wave on both sides
                // instead of using the raw odd/even roster index as a team filter.
                int wave=FormationWave(m.index);
                if(flags&&Rules.npcs>=4&&wave%5==2){
                    var own=cargo[side];
                    bool inStand=own.carrier<0&&own.timer<=0;
                    if(inStand){
                        unit.watchArea=basesByTeam[(side+1)%sides.Length].point;
                        m.duty=BattleDuty.Defend;
                        range=2.8f;
                        var ahead=Vector3.ProjectOnPlane(unit.watchArea-home,Vector3.up).normalized;
                        if(Survey(home+ahead*9,out var lookout)&&player.world.Map.Walkable(lookout)&&
                            !ClosedToControl(lookout+Vector3.up*.9f,own.home+Vector3.up*.93f))return lookout;
                        return home;
                    }
                    // A dropped flag is public. Never follow a hidden carrier.
                    if(own.carrier<0){m.duty=BattleDuty.Recovery;return own.position;}
                }
                int selectedToken=-1;float d=float.PositiveInfinity;
                for(int i=0;i<cargo.Count;i++){
                    var t=cargo[i];
                    // visible represents the local player's minimap. Own carriers
                    // remain known to their teammates even between hostile pings.
                    if(t.carrier<0&&(!t.visible||side==t.team&&t.timer<=0))continue;
                    if(t.carrier>=0&&members[t.carrier].team!=side&&(!Rules.carrierPing||roundTime%6>=1.3f))continue;
                    float distance=(t.position-at).sqrMagnitude/Mathf.Max(1,t.value);
                    if(t.team==side&&wave%3!=0)distance*=.14f;
                    if(!flags){
                        int allocated=0;
                        foreach(var ally in members)if(ally!=m&&!ally.dead&&!ally.removed&&ally.team==side&&ally.task==i)allocated++;
                        distance*=1+allocated*2;
                    }
                    if(t.carrier>=0&&members[t.carrier].team==side)distance*=2;
                    if(distance<d){d=distance;selectedToken=i;}
                }
                if(selectedToken>=0){
                    var t=cargo[selectedToken];
                    m.task=selectedToken;
                    if(t.carrier>=0&&members[t.carrier].team==side){
                        m.duty=BattleDuty.Escort;
                        range=2.2f;
                        var lane=Vector3.ProjectOnPlane(home-t.position,Vector3.up).normalized;
                        var flank=t.position+lane*1.5f+Vector3.Cross(Vector3.up,lane)*(wave%2==0?3:-3);
                        if(Survey(flank,out var screen)&&player.world.Map.Walkable(screen)&&!player.world.Map.UnsafeBank(screen))return screen;
                        range=3.5f;
                    }else m.duty=t.carrier>=0?BattleDuty.Intercept:t.team==side?BattleDuty.Recovery:BattleDuty.Capture;
                    return t.position;
                }
            }
            if(Rules.mode==BattleKind.Territory&&grid!=null){
                float best=float.PositiveInfinity;BattlePost next=null;
                foreach(var square in grid){
                    if(square==null||square.disabled||square.home||square.owner==side||!Adjacent(square,side))continue;
                    float distance=(square.point-at).sqrMagnitude;
                    if(square.owner<0)distance*=.61f;
                    if(distance<best){best=distance;next=square;}
                }
                if(next!=null){m.duty=BattleDuty.Capture;range=next.radius*.6f;return next.point;}
            }
            if(Rules.Posts&&objectives.Count>0){
                float best=float.PositiveInfinity;
                float pressureToGain=StrategicPressure(side);
                // Compare whole-team allocations. On a long map pure distance
                // scoring kept almost everyone inside a secure home sector.
                // Leave a local guard, then release excess squads. Contested posts
                // and the last stand of a defender have no garrison ceiling.
                bool expand=!Rules.Front&&activePosts>sides[side].posts&&sides[side].alive>1;
                int reserve=sides[side].alive>=14&&pressureToGain<.45f?2:1;
                float laneSpan=(layout.southEast-layout.northWest).magnitude*layout.metresPerPixel;
                for(int k=0;k<objectives.Count;k++){
                    var p=objectives[k];
                    if(p.disabled||p.locked||p.home)continue;
                    int assigned=0;
                    foreach(var other in members)if(other.team==side&&!other.dead&&!other.removed&&other.task==k)assigned++;
                    bool ours=p.owner==side,pressure=ours&&(p.contested||p.progress<.995f||p.present[side]==0&&p.lead!=side);
                    float distance=TravelCost(unit,at,p.point);
                    float value=distance/(unit.armor||unit.patrolBike?1.8f:1)+assigned*24+
                        (ours?pressure?-75:assigned==0&&FormationWave(m.index)%4==0?-18:105:0)-(previous==k?27:0);
                    if(unit.patrolBike&&expand){
                        // A fast rider can reach the forward line in time. Give
                        // contested defenses priority only when they lack help.
                        if(!ours){
                            value-=p.owner<0?48:61;
                            if(p.contested)value-=13;
                        }else if(!pressure)value+=laneSpan*.55f;
                        else if(assigned>0&&p.present[side]>0)value+=26;
                    }
                    if(ours&&!pressure&&expand&&assigned>=reserve){
                        // An idle soldier with no productive alternate route can
                        // stay. Keep a local responder when the post is unattended.
                        if(p.present[side]>0||assigned>reserve)value+=laneSpan*.75f;
                    }
                    if(!ours&&expand){
                        // Avoid sending a lone unit across the valley because all
                        // closer approaches already have a few friendly orders.
                        value-=Mathf.Min(assigned,3)*11;
                    }
                    if(k==m.bypassSite&&roundTime<m.bypassUntil)value+=160;
                    if(!ours)value-=pressureToGain*(p.owner<0?24:42);
                    else if(pressure&&unit.Health<40)value+=14;
                    // Acute pressure warrants multiple responders, but stop
                    // pulling idle guards in once friendly numbers are sufficient.
                    if(pressure){
                        int strongest=0;
                        for(int j=0;j<p.present.Length;j++)if(j!=side)strongest=Mathf.Max(strongest,p.present[j]);
                        value-=Mathf.Clamp(strongest-p.present[side]-assigned,-1,3)*10;
                    }
                    if(Rules.mode==BattleKind.TotalWar){
                        bool nextInChain=false;
                        foreach(int j in p.neighbours)if(network[j].owner==side&&network[j].connected){nextInChain=true;break;}
                        if(!ours&&nextInChain)value-=38;
                        if(ours&&!p.connected)value+=45;
                        if(p.supply&&sides[side].supplies<35)value-=32;
                        if(p.parking&&sides[side].vehicles<4)value-=32;
                        if(sides[side].tickets<Rules.tickets*.25f&&ours&&pressure)value-=20;
                    }
                    value-=Mathf.Clamp(p.value-1,-1,4)*17;
                    if(value<best){best=value;m.task=k;}
                }
                if(m.task>=0){
                    var p=objectives[m.task];
                    m.duty=p.owner<0?BattleDuty.Capture:p.owner!=side?BattleDuty.Attack:
                        p.contested||p.progress<.995f?BattleDuty.Reinforce:BattleDuty.Defend;
                    unit.watchArea=p.owner==side?basesByTeam[(side+1)%sides.Length].point:p.point;
                    if(unit.Sharpshooter&&!unit.armor&&!unit.patrolBike&&AssignWatch(unit,m,p.point,out var perch)){
                        unit.watchArea=p.point;
                        m.duty=BattleDuty.Sniper;range=.85f;return perch;
                    }
                    if(unit.armor||unit.patrolBike){range=Mathf.Max(.85f,p.interiorRadius*.43f);return p.point;}
                    return FlankPoint(m,p,at,out range);
                }
            }
            m.duty=m.searchUntil>roundTime?BattleDuty.Patrol:BattleDuty.Search;
            int phase=(int)(roundTime/17)+m.index;
            if(objectives.Count>0){
                var p=objectives[SweepSector(m,at,unit.patrolBike)];
                unit.watchArea=p.point;
                if(unit.Sharpshooter&&!unit.armor&&!unit.patrolBike&&AssignWatch(unit,m,p.point,out var perch)){
                    m.duty=BattleDuty.Sniper;range=.85f;return perch;
                }
                return p.point;
            }
            if(player.stations.Count>0)return player.stations[phase%player.stations.Count];
            return home;
        }
        // Keep a chosen lane for more than one strategy tick. A sightline
        // describes the objective, not permission to fire at an unseen unit.
        bool AssignWatch(ValleyCharacterDemo unit,BattleMember member,Vector3 goal,out Vector3 point){
            var at=unit.Position;
            point=member.lookout;
            if((member.watched-goal).sqrMagnitude<.25f&&member.lookoutUntil>roundTime)
                return member.lookoutChosen;
            member.watched=goal;
            bool found=unit.WindowWatch(goal,out point)||TryPost(at,goal,out point)||
                TryStreetWatch(unit,goal,out point);
            member.lookout=point;
            member.lookoutChosen=found;
            member.lookoutUntil=roundTime+(found?7.5f:2.2f);
            return found;
        }
        bool TryStreetWatch(ValleyCharacterDemo unit,Vector3 goal,out Vector3 point){
            point=default;
            var at=unit.Position;
            var away=Vector3.ProjectOnPlane(at-goal,Vector3.up);
            if(away.sqrMagnitude<15*15||away.sqrMagnitude>56*56)return false;
            float radius=Mathf.Clamp(away.magnitude-3,16,38);
            var axis=away.normalized;
            var flank=Vector3.Cross(Vector3.up,axis);
            float sign=(FormationWave(unit.MatchSlot+1)&1)==0?1:-1;
            for(int j=0;j<5;j++){
                float shift=((j+1)/2)*(j%2==1?1:-1)*sign*2.2f;
                if(!Survey(goal+axis*radius+flank*shift,out var p)||Mathf.Abs(at.y-p.y)>2.6f||
                    !player.world.Map.Walkable(p)||player.world.Map.UnsafeBank(p)||player.world.Map.RiverAbove(p+Vector3.up*.16f)||
                    Physics.CheckCapsule(p+Vector3.up*.28f,p+Vector3.up*1.14f,.25f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                // A berm below the barrel or a solid shoulder to duck behind.
                var chest=p+Vector3.up*.6f;
                if(!ClosedToControl(p+Vector3.up*.36f,p+Vector3.up*.36f-axis*3.4f)&&
                   !ClosedToControl(chest-flank*1.65f,chest+flank*1.65f))continue;
                if(ClosedToControl(at+Vector3.up*.75f,p+Vector3.up*.75f)||!unit.LookoutSight(p,goal))continue;
                point=p;return true;
            }
            return false;
        }
        bool TryPost(Vector3 at,Vector3 goal,out Vector3 point){
            float best=0;int checks=0;point=default;
            foreach(var p in player.stations){
                var h=p.y-goal.y;
                if(h<1.55f||(p-goal).sqrMagnitude>95*95||(p-at).sqrMagnitude>54*54)continue;
                float score=h-.048f*Vector3.Distance(at,p)-.024f*Vector3.Distance(goal,p);
                if(score<=best||checks++>=4||Physics.Linecast(p+Vector3.up*.9f,goal+Vector3.up*.7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                best=score;point=p;
            }
            return best>0;
        }
    }
}
