from gbb_art import box,pin,cord,export,math,Path
x,y=-.105/.79,.162/.79
for z in [-.145,.385]:
 box('Plate',-.104,.071,z,.062,.019,.064,.004)
 box('Blue',x,.123,z,.012,.102,.041,.003)
 for a in [-1,1]:
  pin('Pins',-.14,.081,z+.019*a,.005,.009,True)
  box('Plate',x+.029*a,.184,z,.007,.074,.022,.002)
 box('Plate',x,.17,z,.066,.012,.025,.002)
 if z<0:
  cord('Plate',[(x+.026*math.cos(i*math.pi/32),y+.026*math.sin(i*math.pi/32),z) for i in range(65)],.004)
 else:
  box('Pins',x,.189,z,.004,.032,.006)
  box('Blue',x,.202,z,.005,.005,.007)
box('Plate',.01,-.086,-.36,.139,.024,.24,.009)
for j in range(10):
 box('Blue',.01,-.099,-.466+j*.023,.124,.009,.015,.003)
for a in [-1,1]:
 for j in range(6):
  pin('Pins',.086*a,-.056,-.434+.159*j,.0048,.007,True)
export(Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FlagCase/Fittings.fbx')
