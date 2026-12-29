"""Original, deterministic close-prop foley for the player. Requires numpy.
Run from the repository root. Samples and contact voices use no recordings.
"""
from pathlib import Path
import math
import uuid
import re
import wave
import numpy as np

FS = 48000
OUT = Path("unity/Assets/Valley/Resources/FieldFoley")
SEED = 701034
# Modal frequencies are artistic choices for the props; not physical gun data.
MATERIAL = {
    "Plastic": ((418, 811, 1252, 1987, 4053), .024),
    "Timber": ((230, 602, 1009, 1901, 2310), .034),
    "Alloy": ((636, 1458, 2393, 3329, 6818), .063),
    "Drum": ((153, 421, 957, 1350, 3146), .041),
    "Key": ((697, 1344, 2407, 3944, 7198), .022),
    "Seat": ((137, 326, 1061, 2284, 4656), .030),
    "Empty": ((532, 1023, 2071, 3781, 5970), .037),
    "Charm": ((951, 1758, 2744, 4458, 6374), .049),
    "Case": ((451, 1717, 3046, 6581, 7433), .080),
}
SWEEP = {"Palm": (.140, .0015), "Cloth": (.245, .0035), "Lift": (.242, .005), "Tape": (.124, .0003)}
SPACE = {"Shade": .312, "Court": .451}
# Short after-movements. Append to preserve all existing seeds and takes.
FEEDBACK = {"Stock": .149, "Buffer": .083, "Rattle": .107}

def shape(rng, key):
    duration = FEEDBACK.get(key, SPACE.get(key, SWEEP.get(key,(.260,0))[0]))
    t = np.arange(round(duration*FS))/FS
    buf = np.zeros_like(t)
    def grain(ay, width):
        f = np.fft.rfftfreq(len(t),1/FS)
        v = np.fft.rfft(rng.standard_normal(len(t)))
        bell = np.exp(-0.5*((f-ay)/width)**2)*np.minimum(1,f/220)
        signal = np.fft.irfft(v*bell,n=len(t))
        return signal/(signal.std()+1e-8)
    def strike(mat, at, gain, pitch):
        nonlocal buf
        freqs,tau = MATERIAL[mat]
        a = np.maximum(0,t-at)
        on = 1-np.exp(-a*8000)
        ring = 0
        for i,hz in enumerate(freqs):
            amp = rng.uniform(.8,1.14)/(1+.38*i)
            ring += amp*np.sin(2*np.pi*a*hz*pitch+rng.uniform(-1,1))*np.exp(-a*(1+.38*i)/tau)
        if mat in ("Alloy","Charm","Key"):
            # A held object sheds energy quickly through the supporting hand.
            # The hard first contact, body knock and short residual chatter
            # are separate broadband events. Avoid sustained bell-like tones.
            tiny=mat=="Charm"
            fall=.006 if tiny else .009 if mat=="Key" else .015
            fast=np.exp(-a/fall)
            ring *= .36*np.exp(-a/(fall*1.27))
            # Several short, overlapping modes keep a bright metallic edge
            # on a hard tap without the same pitched tail at each contact.
            for centre in (1580,2520,5180):
                ringing=grain(centre*rng.uniform(.91,1.15),rng.uniform(47,97))
                ring+=ringing*np.exp(-a/(1.65*fall))*(.16 if tiny else .124)
            body=(grain(355,195)+.47*grain(830,410))*(.26 if tiny else .67)
            grit=grain(3300,2200)*(.90 if tiny else .73)+grain(6600,2210)*.23
            bite=grit*np.exp(-a/(.0027 if tiny else .0041))
            seam=grain(1850,1470)*np.exp(-a/(fall*2.15))*(.18+.13*np.sin(a*340))
            buf+=gain*on*(body*fast+ring+bite+seam)
            # Spring-back and stop. The smaller charm already has four taps.
            if not tiny:
                slip=np.maximum(0,a-rng.uniform(.011,.024))
                buf+=gain*(1-np.exp(-slip*5200))*np.exp(-slip/.008)*(.60*grit+.41*body)
        elif mat in ("Plastic","Timber","Drum","Seat","Empty","Case"):
            # Short impulses damped by the palm, followed by a broad
            # material response and the much softer release of pressure.
            # Keep these events aperiodic even for repeated magazine seats.
            base,thickness,decay,rough,metal = {
                "Plastic":(995,470,.010,.77,.08),
                "Timber":(355,217,.017,.26,.04),
                "Drum":(321,221,.024,.54,.23),
                "Seat":(310,238,.016,.78,.42),
                "Empty":(1030,520,.010,.95,.66),
                "Case":(2150,710,.026,.71,.88),
            }[mat]
            decay *= rng.uniform(.88,1.14)
            body = grain(base*pitch,thickness)
            edge = grain(2200*pitch,1520)
            fine = grain(6560*rng.uniform(.91,1.07),2300)
            friction = grain(1300,820)*(.6+.28*grain(62,52))
            short = np.exp(-a/(.0028 if mat!="Timber" else .005))
            noise = .96*body*np.exp(-a/decay)
            noise += (rough*edge+(.24+.7*metal)*fine)*short
            noise += friction*(.16+rough*.19)*np.exp(-a/(decay*1.58))
            noise += .12*ring*np.exp(-a/(decay*.72))
            for j in range(3):
                centre=(1540+1850*j)*pitch*rng.uniform(.81,1.17)
                noise += metal*grain(centre,58+32*j)*np.exp(-a/(decay*(2.25-.38*j)))*.45
            if mat=="Timber":
                # A coarse stroke across the grain ends with a dull heel.
                g=np.exp(-((a-.020)/.019)**2)
                noise+=g*(.46*friction+.21*grain(2350,1400))
                noise+=.56*grain(184,95)*np.exp(-a/.027)
            elif mat=="Plastic":
                # Snap of a light tab, then the case brushes the sleeve.
                dt=np.maximum(0,a-rng.uniform(.023,.036))
                noise+=.38*(body+fine)*np.exp(-dt/.006)*(1-np.exp(-dt*5000))
                noise+=.24*friction*np.exp(-((a-.039)/.029)**2)
            elif mat=="Seat":
                # A firm stop with a soft low-frequency aftershock.
                noise+=.71*grain(178,120)*np.exp(-a/.028)
            elif mat=="Drum":
                noise+=.26*edge*np.exp(-a/.029)
            if mat=="Case":
                # Neighboring pieces have different sizes and lose energy
                # at different rates as they scatter. A second touch is much
                # shorter than the first one, with no fixed rhythm.
                for bounce in range(2):
                    lag=rng.uniform(.015,.035)+bounce*rng.uniform(.031,.057)
                    dt=np.maximum(0,a-lag)
                    noise += (.6-.2*bounce)*(edge+.74*fine)*(1-np.exp(-dt*8300))*np.exp(-dt/.005)
            elif mat in ("Plastic","Timber","Seat"):
                dt=np.maximum(0,a-rng.uniform(.009,.022))
                noise += .52*(body+.68*edge)*(1-np.exp(-dt*4800))*np.exp(-dt/.009)
            buf+=gain*on*noise
        else:
            raise KeyError(mat)
    if key in FEEDBACK:
        # Recorded at the motion peak, after the dry report. Each bed is
        # broadband and hand-damped, with no sustained tonal oscillator.
        def knock(at, low, width, amplitude, decay, ramp):
            age = np.maximum(0, t-at)
            return (grain(low, width)*amplitude*(1-np.exp(-age/ramp))*np.exp(-age/decay))
        if key == "Stock":
            # Weight arriving in cloth over a shoulder, then the strap tab.
            buf += knock(0, 178, 101, 1.08, .031, .00175)
            buf += knock(.001, 560, 261, .52, .018, .0009)
            buf += knock(.002, 1240, 870, .38, .010, .0006)
            buf += knock(rng.uniform(.022,.036), 1943, 730, .18, .014, .00045)
            buf += grain(780, 469)*np.exp(-((t-.049)/.029)**2)*.081
        elif key == "Buffer":
            # A spring compresses in a padded guide, with a short stop.
            buf += knock(0, 402, 208, .94, .014, .00043)
            buf += knock(.001, 2230, 1240, .59, .005, .0002)
            buf += knock(.0002, 5320, 1760, .33, .003, .00016)
            seat = rng.uniform(.010,.016)
            buf += knock(seat, 760, 293, .59, .009, .00051)
            buf += knock(seat, 2860, 1107, .41, .006, .00012)
        else:
            # Lightweight plastic rails and loose wheels. The second and
            # third contacts are progressively softer and further apart.
            for at, level in ((0,1),(rng.uniform(.011,.016),.62),(rng.uniform(.029,.039),.35)):
                buf += knock(at, 590, 280, level, .010, .00042)
                buf += knock(at, rng.uniform(1410,1830), 601, level*.7, .0065, .00025)
                buf += knock(at, 3960, 1110, level*.28, .004, .00032)
    elif key in SWEEP:
        _,length = SWEEP[key]
        envelope = np.sin(np.pi*t/duration)**1.32
        grains = abs(grain(51 if key=="Tape" else 25,20))
        buf += (grain(327,260)+.34*grain(1500,1150)+.15*grain(4600,1700))*envelope*(.24+np.minimum(1,grains)*.48)
        if key=="Lift":
            buf += .53*envelope*grain(166,74)
        for i in range(17):
            at=rng.uniform(.02,duration-.022)
            buf += grain(2370,1270)*.31*np.exp(-((t-at)/length)**2)
    elif key in SPACE:
        # Decorrelation of room and open court; neither contains the dry transient.
        seed = grain(313,224)+.45*grain(1285,648)
        delays = (.019,.037,.056,.104) if key=="Shade" else (.054,.093,.159,.188)
        for i,d in enumerate(delays):
            a=np.maximum(0,t-d)
            buf+=np.roll(seed,int(d*FS))*(1-np.exp(-a*700))*np.exp(-a*(12 if key=="Court" else 21))/(1+.55*i)
    else:
        strike(key,.00022,1,rng.uniform(.963,1.014))
        if key in ("Key","Seat","Empty"):
            strike("Drum",.0037,.61,.92)
            strike(key,.019 if key!="Empty" else .038,.36,1.17)
        if key in ("Charm","Case"):
            for i,d in enumerate([.012,.049,.069,.106]):
                strike(key,d+rng.uniform(0,.004),.62/(1+.37*i),rng.uniform(.71,1.43))
        if key=="Seat":
            buf+=grain(211,120)*.48*np.exp(-((t-.014)/.012)**2)
    buf-=buf.mean()
    buf*=np.minimum(1,(duration-t)*70)*np.minimum(1,t*13000)
    return np.rint(25000*buf/np.abs(buf).max()).astype("<i2")

def emit(only=None):
    tmpl=(OUT/"Bolt.wav.meta").read_text(encoding="utf8")
    for i,key in enumerate([*MATERIAL,*SWEEP,*SPACE,*FEEDBACK]):
        if only is not None and key not in only:
            continue
        for take in range(2):
            path=OUT/f"Touch{key}{take}.wav"
            samples=shape(np.random.default_rng(SEED+i*64+take),key)
            with wave.open(str(path),"wb") as w:
                w.setparams((1,2,FS,len(samples),"NONE","not compressed"))
                w.writeframes(samples.tobytes())
            meta=path.with_name(path.name+".meta")
            if not meta.exists():
                uid=uuid.uuid5(uuid.NAMESPACE_URL,"valley-camcorder/foley/"+path.name).hex
                meta.write_text(re.sub("guid: [0-9a-f]+","guid: "+uid,tmpl),encoding="utf8")
            print(path.name,len(samples),round(float(np.sqrt(np.mean((samples/32768.)**2))),4))
if __name__=="__main__":
    emit()

