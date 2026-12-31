"""Edit the project's existing explosion recordings into mono vehicle cues.

Run with numpy from this folder. Only the short edits are loaded by the game.
Use no new input recordings and never depend on clip enumeration order.
"""
import argparse
from pathlib import Path
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Resources'
RATE = 32000

def layer(t, sound, onset, pitch, pre, decay, stop):
    path = ROOT / ('ValleyEffects' if sound == 'body' else 'ValleyFixtureAudio') / f'blast-{sound}.wav'
    with wave.open(str(path)) as src:
        assert src.getsampwidth() == 2
        track = np.frombuffer(src.readframes(src.getnframes()), '<i2')
        track = track.reshape(-1, src.getnchannels()).mean(1) / 32768.
        dt = t - onset
        samples = np.interp((dt*pitch + pre)*src.getframerate(),np.arange(len(track)),track,left=0,right=0)
        return samples*np.clip(dt/.0016,0,1)*np.exp(-np.maximum(0,dt-.06)/decay)*np.clip((stop-dt)/.11,0,1)**2

def colour(y, low, high, knee, boost):
    # Shape a broad bass shelf, reject subsonic motion and keep the
    # pressure transient audible through smaller speakers at a distance.
    size = len(y)+2*RATE
    f = np.fft.rfftfreq(size,1/RATE)
    band = (1-1/(1+(f/low)**4))/(1+(f/high)**4)
    shelf = 1 + boost/(1+(f/knee)**3)
    return np.fft.irfft(np.fft.rfft(y,size)*band*shelf,size)[:len(y)]

def save(dest, t, y):
    y = np.tanh(y*1.55)
    y *= np.minimum(1,t/.002)*np.minimum(1,(t[-1]-t)/.076)**2
    y *= .915/max(abs(y))
    with wave.open(str(dest), 'wb') as out:
        out.setparams((1,2,RATE,0,'NONE','NONE'))
        out.writeframes(np.round(y*32767).astype('<i2').tobytes())
    print(dest.name, 'peak', round(max(abs(y)),3),'rms',round(np.sqrt(np.mean(y**2)),3))

def mix(out):
    t = np.arange(round(RATE*1.96))/RATE
    for name, crack, speed in [('HunterA',22,1.),('HunterB',20,.938)]:
        # Sharp report, body and one slower reflection, with different attacks.
        bark = layer(t,crack,0,1.10*speed,.013 if crack==22 else 0,.23,.65)
        body = layer(t,'body',.002,.812*speed,0,.315,.51)
        tail = layer(t,1,.011,.925*speed,.019,.91,1.9)
        room = layer(t,19,.09,.905,0,.52,1.5)
        y = colour(.73*bark+.71*body+.75*tail+.27*room,34,11700,165,.53)
        save(out/(name+'.wav'),t,y)
    # At range the listener only hears the slow, low body of the report.
    t = np.arange(round(RATE*1.41))/RATE
    sub = layer(t,1,0,.848,.012,.57,1.38)
    low = layer(t,'body',.013,.724,0,.184,.53)
    drift = layer(t,19,.052,.86,0,.43,1.23)
    y = colour(.57*sub+.91*low+.32*drift,32,239,106,.55)
    save(out/'FarPressure.wav',t,y)

if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('--output',type=Path,default=ROOT/'HouseArmor')
    mix(cli.parse_args().output)
