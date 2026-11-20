"""Bevelled mechanical trim shared by the three concept-art launchers."""


def build_weapon_details():
    steel=rgb(0x6f7472);dark=rgb(0x23292a);gasket=rgb(0x303437)

    def fastener(name,side,x,y,z,r=.0032):
        lathe(name,"body","Recessed six-sided fastener",[(0,r*1.20,r*1.20),(side*.0008,r,r)],dark,sides=20,center=(x,y,z),axis="x")
        lathe(name,"body","Machined hex screw head",[(side*.0009,r*.80,r*.80),(side*.0014,r*.80,r*.80)],steel,sides=6,center=(x,y,z),axis="x")
        box(name,"body","Screwdriver slot",[x+side*.00148,y,z],[.00008,r*.27,r*1.05],dark)
    for kind in ("pistol","rifle","smg"):
        name=asset("weapon_"+kind+"_trim","Concept-art launcher mechanical finish")
        group=ASSETS[name]
        group["source"]={"reference":"Original user concept art: cargunpistol / cargunrifletype2 / cargunsubmachine",
                         "features":["bevelled panel trim","recessed fasteners","mould parting lines","grip texture","wire and feed-channel clearance"]}
        if kind=="rifle":
            x=.0707;y=.030;z=-.273;width=.116;height=.054
            for yy in (-height/2,height/2):
                box(name,"body","Loading port rounded lip",[x,y+yy,z],[.003,.0025,width+.007],steel,.0008)
            for zz in (-width/2,width/2):
                box(name,"body","Loading port guide lip",[x,y,z+zz],[.003,height,.0025],steel,.0008)
            # These guide lips remain outside the actual miniature channel.
            for side in (-1,1):
                for zz in (-.442,-.337,-.188,-.068,.112):
                    fastener(name,side,side*.068,.063,zz,.00235)
                box(name,"body","Housing separation seam",[side*.0685,-.040,-.090],[.0011,.0015,.406],gasket,.00035)
                for zz in (.057,-.556):
                    for j in range(5):
                        box(name,"body","Fine grip ribs",[side*.0413,-.143-j*.016,zz+.010],[.0019,.0028,.045],gasket,.0007)
                # Front cover screws are clear of the moving orange booster.
                for zz in (-.90,-1.13):
                    fastener(name,side,side*.050,.052,zz,.0024)
        elif kind=="pistol":
            for side in (-1,1):
                for zz in (-.600,-.478,-.115,.061):
                    fastener(name,side,side*.075,.039,zz,.0021)
                box(name,"body","Moulded cover parting line",[side*.0756,-.027,-.492],[.0008,.0012,.205],gasket,.0003)
                for j in range(5):
                    box(name,"body","Main grip anti-slip ribs",[side*.043,-.134-j*.015,.074],[.0018,.0028,.043],dark,.0008)
            tube(name,"body","Protected red motor lead",[
                ((-.027,-.081,.086),.00145,.00145),((-.029,-.122,.086),.00145,.00145),
                ((-.025,-.190,.081),.00145,.00145)],rgb(0xa33e32),sides=10,density=2)
            tube(name,"body","Protected blue return lead",[
                ((-.024,-.081,.090),.00125,.00125),((-.025,-.126,.090),.00125,.00125),
                ((-.021,-.191,.085),.00125,.00125)],rgb(0x345f96),sides=10,density=2)
        else:
            for side in (-1,1):
                for zz in (-.66,-.49,-.26,-.04,.12):
                    fastener(name,side,side*.076,.048,zz,.0022)
                box(name,"body","Receiver upper seam",[side*.077,.075,-.264],[.0011,.0014,.683],gasket,.0003)
                for zz in (.060,-.59):
                    for j in range(6):
                        box(name,"body","Moulded grip texture",[side*.044,-.141-j*.017,zz],[.002,.0029,.044],dark,.0007)
                for zz in (-.57,-.51):
                    fastener(name,side,side*.058,-.032,zz,.0024)
            box(name,"body","Spiral cartridge seating gasket",[0,-.062,-.180],[.153,.005,.186],gasket,.0015)
