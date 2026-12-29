"""SVX liftgate section in vehicle metres, measured from the short donor shell.

Measured pillars, sill, glazing and plate artwork stay fixed in scale.
The press depth, radii and hem return are inferred from rear photo 4.
"""

def smooth(x):
    t=max(0.,min(1.,x))
    return t*t*(3.-2.*t)

def wall(x,h):
    return 2.334-.094*(abs(x)/.75)**2-.05*((h-.72)/.49)**2

def arch(x,h):
    # Slight taper of the sidewalls toward the lower pair of radiused corners.
    s=(h-.537)/.349
    mid=.314+.034*s
    r=.048
    dx=abs(x)-mid+r
    dy=abs(h-.7115)-.1745+r
    sdf=((max(0.,dx)**2+max(0.,dy)**2)**.5+min(0.,max(dx,dy)))-r
    return 1-smooth((sdf+.047)/.062)

def pressing(x,h):
    base=wall(x,h)
    seat=2.2755-.016*(abs(x)/.37)**4-.004*((h-.718)/.21)**2
    lip=.005*(1.-smooth((abs(x)-.305)/.056))*smooth((h-.849)/.028)*(1.-smooth((h-.877)/.017))
    return base+(seat-base)*arch(x,h)+lip
