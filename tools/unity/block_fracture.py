"""Keep existing planks, struts, fasteners and transfers in authored groups.
All fracture meshes are partitioned from the primary Blender object.
An unbroken instance renders the original object with its normal LOD.
"""
from block_shell import *
from block_plan import grade_at

FAMILIES={'Masonry','Booth','Office','Platform','Call','Drinks','Streetlight','Climber','Swing','Bars','Seesaw','Basketball',
          'Bin','Toy','Planter','Board','Stored','Bench','Picnic','CycleRack',
          'Fence','Bollard','Mirror','Sorting','Rest','Banner','Guide','Vent','Divider','Signal','Utility','Display','Transit'}

def fragments(key):
    src=shapes[key]
    # Direct faces are transfers or folded sheet metal. Retain each complete
    # box or rod. A split through its six faces would make a hollow shard.
    ends=dict(src.modules)
    units=[]
    start=0
    while start<len(src.f):
        end=ends.get(start,start+1)
        assert end>start
        units.append((start,end))
        start=end
    assert len(units)>=2,key
    coords=np.asarray(src.p)
    centres=[];weights=[]
    for a,b in units:
        v=coords[src.f[a][0]:src.f[b-1][-1]+1]
        centres.append((v.min(axis=0)+v.max(axis=0))*.5)
        weights.append(np.linalg.norm(np.ptp(v,axis=0))+.017)
    weights=np.array(weights)
    points=np.array(centres)
    # Split the spatially longest cluster at a module boundary, always
    # carrying small decals and screw heads with the nearest larger region.
    groups=[np.arange(len(points))]
    count=min(5,max(2,len(units)//6))
    while len(groups)<count:
        rank=lambda g:0 if len(g)<2 else np.max(np.ptp(points[g],axis=0))*math.sqrt(weights[g].sum())
        group=max(groups,key=rank)
        if rank(group)<.015:break
        axis=np.argmax(np.ptp(points[group],axis=0))
        order=group[points[group,axis].argsort(kind='stable')]
        cut=1+np.argmin(abs(weights[order].cumsum()[:-1]-.5*weights[order].sum()))
        groups=[g for g in groups if g is not group]+[order[:cut],order[cut:]]
    names=[]
    used=0
    for k,g in enumerate(groups):
        p=part(key+'_splinter_'+str(k))
        for u in g:
            a,b=units[u]
            for face in src.f[a:b]:
                n=len(p.p)
                p.p.extend(src.p[i] for i in face)
                p.c.extend(src.c[i] for i in face)
                p.uv.extend(src.uv[i] for i in face)
                p.f.append(tuple(range(n,n+len(face))))
        names.append(p.name)
        used+=len(p.p)
    assert used==len(src.p) and len(names)>=2,(key,used,len(src.p))
    return names

def fracture():
    catalogue={}
    for item in pieces:
        if item['kind'] not in FAMILIES:continue
        model=item['model']
        if model not in catalogue:catalogue[model]=fragments(model)
    idx={key:i for i,key in enumerate(shapes)}
    for item in pieces:
        if item['model'] in catalogue:item['parts']=[idx[k] for k in catalogue[item['model']]]
    print("YARD PARTS",len(catalogue),sum(len(t) for t in catalogue.values()))

def glass():
    # Use real openings behind all display panes, including the upper hall.
    # A guardhouse is hollow and can be seen through from either side.
    for key,tag in [('CounterGlass',8),('BoothGlass',2)]:
        p=Painted(key)
        p.box((tag,'7daca8' if tag==8 else '96c3bb'),0,0,0,1,1,.017)
    count=0
    # The sign and seat attach to the frame. Each opening has an
    # individual collider, so a single hit only clears that window.
    for item in list(pieces):
        if item['kind']=='Transit':
            base=item['at'];angle=item['yaw']
            for j in range(4):
                pos=((j-1.5)*1.34,1.222,-.664)
                place('BoothGlass',tr(pos,base,angle),angle,style=106,kind='Pane',
                      group=item['group'],limit=186,scale=(1.236,1.76,1))
            for side in (-1,1):
                pos=(side*2.68,1.201,-.051)
                place('BoothGlass',tr(pos,base,angle),angle+90*side,style=106,kind='Pane',
                      group=item['group'],limit=186,scale=(1.092,1.817,1))
            count+=6
            continue
        if item['kind'] not in ('Booth','Arcade'):continue
        base=item['at'];angle=item['yaw']
        for side in range(4):
            if item['kind']=='Booth':
                span,depth=(3.86,1.55) if side%2==0 else (3.1,1.93)
                width=(span-.385)/4
                for k in range(4):
                    if side==0 and k==0:continue
                    at=tr(tr(((k-1.5)*width,1.797,depth+.006),(0,0,0),side*90),base,angle)
                    place('BoothGlass',at,angle+side*90,style=106,kind='Pane',group=item['group'],limit=151,
                          scale=(width-.033,1.223,1))
                    count+=1
            elif side%2==0:
                for floor in (0,1):
                    for j in range(4):
                        bx=(-1 if j<2 else 1)*(3.952+4.521*(j in (0,3)))
                        for k in range(4):
                            pos=tr((bx+(k-1.5)*1.052,1.43+3.33*floor,6.257),(0,0,0),side*90)
                            place('CounterGlass',tr(pos,base,angle),angle+side*90,style=106,kind='Pane',
                                  scale=(1.011,1.827,1),limit=147)
                            count+=1
    print('SHOP AND BOOTH PANES',count)
