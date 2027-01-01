"""Re-edit the existing game's mono cues. No external files are required.

Run with numpy. --preview writes an audition only to a chosen scratch folder.
"""
from pathlib import Path
import argparse
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Resources'
RATE = 32000


def source(name):
    with wave.open(str(ROOT / (name+'.wav'))) as stream:
        assert stream.getsampwidth() == 2
        x = np.frombuffer(stream.readframes(stream.getnframes()), '<i2')
        x = x.reshape(-1, stream.getnchannels()).mean(1) / 32768.
        return x / max(.02, abs(x).max()), stream.getframerate()


def take(t, name, at, rate, duration, level, low=40, high=10400, start=0., fade=.055):
    x, hz = source(name)
    local = t-at
    seg = np.interp((local*rate+start)*hz, np.arange(len(x)), x, left=0, right=0)
    seg *= np.clip(local/.0011,0,1)*np.clip((duration-local)/fade,0,1)**2
    # Gentle shelf and easy roll-off, with padding to keep tails out of the attack.
    n = len(t)+RATE
    f = np.fft.rfftfreq(n,1/RATE)
    shape = (1-1/(1+(f/low)**4))/(1+(f/high)**4)
    return level*np.fft.irfft(np.fft.rfft(seg,n)*shape,n)[:len(t)]


def save(path, data, peak=.89):
    data *= np.clip(np.arange(len(data))/28,0,1)*np.clip(np.arange(len(data))[::-1]/350,0,1)
    data *= peak/max(.0001,abs(data).max())
    with wave.open(str(path), 'wb') as file:
        file.setparams((1,2,RATE,0,'NONE','NONE'))
        file.writeframes(np.rint(data*32767).astype('<i2').tobytes())
    print(path.name, f'peak={abs(data).max():.3f} rms={np.mean(data**2)**.5:.3f}')
    return data


def mounted(dest):
    t = np.arange(round(.515*RATE))/RATE
    clips = []
    for i,(press,rate,tick,snap) in enumerate([('A',.79,.047,'ServiceReport'),
                                              ('B',.85,.054,'ServiceReportB'),
                                              ('A',.89,.044,'ServiceReportB')]):
        # Keep the onset of the original Pop. Tuck a hard, short report
        # behind it and leave a separate low impulse under the bolt return.
        metal = take(t,'HouseArmor/Pop',0,.71+rate*.2,.13,.46,260,7500)
        metal += take(t,'FieldFoley/'+snap,.002,rate,.154,.78,240,8500)
        metal += take(t,'FieldFoley/HeavyPulse',.004,.91-rate*.17,.226,.56,97,4700)
        metal += take(t,'FieldFoley/MagLock',tick,.64+.04*i,.128,.39,340,5600)
        body = take(t,'HouseArmor/Hunter'+press,.004,rate*1.19,.438,1.41,49,480,.005,.287)
        body += take(t,'HouseArmor/Hunter'+press,.021,rate,.44,.48,95,1230,.022,.301)
        y = np.tanh(1.5*(metal+body)) * np.exp(-np.maximum(t-.052,0)/.129)
        clips.append(save(dest/f'Mounted{i}.wav',y))
    return clips


def handset(dest):
    # Trim the existing keypad recording, plastic contacts and motor.
    def key(t,start,speed,volume,span=.075):
        return take(t,'MotherSmsKey',start,speed,span,volume,350,6700,0,.022)
    t = np.arange(int(.135*RATE))/RATE
    for name,speed in [('digit',1.06),('menu',.89),('ok',1.21),('cancel',.77)]:
        snap = take(t,'FieldFoley/TouchPlastic1',0,1.44,.064,.6,540,6800,0,.025)
        snap += take(t,'ValleyEffects/latch',.028,1.8,.059,.26,630,5500,0,.025)
        save(dest/f'fold-{name}.wav',snap+key(t,.004,speed,.54))
    t = np.arange(int(.59*RATE))/RATE
    motor = take(t,'ValleyEffects/motor-pistol',0,1.23,.212,.64,60,640,.045,.075)
    motor += take(t,'ValleyEffects/motor-pistol',.26,1.20,.21,.46,65,620,.051,.075)
    notice = key(t,.026,1.28,.61,.085)+key(t,.138,1.28,.55,.081)+key(t,.306,1.28,.73,.143)
    save(dest/'fold-incoming.wav',motor+notice)
    save(dest/'fold-sent.wav',key(t,.003,1.13,.78,.115)+key(t,.149,1.43,.7,.109))
    save(dest/'fold-transmit.wav',key(t,.005,.98,.68,.126)+key(t,.077,1.09,.31,.102))
    hinge = take(t,'FieldFoley/TouchPlastic0',0,.87,.19,.51,150,7600)
    hinge += take(t,'ValleyEffects/latch',.113,1.22,.16,.61)
    save(dest/'fold-open.wav',hinge)
    slam = take(t,'ValleyEffects/latch',0,.76,.21,.9)
    slam += take(t,'FieldFoley/TouchPlastic1',.002,.68,.27,.75,90,5100)
    slam += take(t,'FieldFoley/TouchPalm1',.011,.83,.23,1,70,2500)
    save(dest/'fold-shut.wav',np.tanh(slam*1.41))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--preview',type=Path)
    folder = parser.parse_args().preview
    if folder:
        folder.mkdir(parents=True,exist_ok=True)
    clips = mounted(folder or ROOT/'HouseArmor')
    handset(folder or ROOT/'ValleyEffects')
    if folder:
        volley = np.zeros(2*RATE)
        for i in range(13):
            at = int(i*.103*RATE)
            clip = clips[i%len(clips)]
            volley[at:at+len(clip)] += clip*.75
        save(folder/'salvo.wav',volley)
