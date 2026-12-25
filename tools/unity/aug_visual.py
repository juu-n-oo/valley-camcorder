"""AUG visual variant. Reference: supplied AUG.mp4 at 5, 12, 19 and 34 s."""
from gbb_art import box,pin,cord,outline,export,bpy,groups,math

def model(path):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 groups.clear()
 # Raised comb, rounded rear shoulder pad and long molded shell.
 outline('Khaki',[(-304,56),(-298,76),(-284,83),(39,83),(43,26),(9,19),(-43,12),(-66,4),(-76,-19),(-187,-28),(-220,-37),(-239,-55),(-243,-87),(-293,-87)],.057,edge=.009)
 outline('Rubber',[(-313,59),(-305,75),(-295,75),(-282,-86),(-303,-89)],.058,edge=.004)
 outline('Khaki',[(-49,26),(17,28),(22,5),(6,-12),(-5,-42),(-5,-66),(66,-66),(77,-61),(129,22),(113,34),(195,39),(177,19),(158,14),(145,5),(86,-69),(75,-75),(-42,-79),(-48,-63),(-42,-34),(-30,-8),(-31,7)],.036,edge=.004)
 # Stock spine with scalloped side panels and recessed ejection port
 for s in (-1,1):
  outline('Khaki',[(-279,5),(-275,51),(-62,51),(-67,12),(-171,-14),(-219,-27),(-240,-40),(-249,-64),(-266,-64)],.004,x=s*.028,edge=.0017)
  box('Inset',s*.029,.064,-.12,.002,.026,.079,.001)
  box('Slide' if s>0 else 'EdgeTan',s*.030,.064,-.119,.002,.021,.071,.0009)
  for j in range(3):box('EdgeTan',s*.0286,.061,-.006+j*.006,.002,.023,.002,.0006,.38)
  box('Inset',s*.031,.019,-.17,.001,.033,.014)
  pin('Chamber',s*.031,.003,-.17,.004,.005,True)
  pin('Chamber',s*.031,.019,-.27,.006,.006,True)
  cord('EdgeTan',[(s*.035,.022+.024*math.sin(j*math.pi/16),-.27+.009*math.cos(j*math.pi/16)) for j in range(33)],.0016)
  pin('Inset',s*.03,-.052,-.255,.006,.002,True)
  box('Selector',s*.027,.024,.011,.012,.012,.019,.002)
 outline('Trigger',[(20,25),(41,26),(37,10),(41,-2),(23,1)],.015,edge=.002)
 # Fixed adapter and slim straight lower magazine with distinct sliding foot.
 outline('Chamber',[(-164,3),(-96,8),(-98,-69),(-162,-69)],.039,edge=.003)
 box('Inset',0,-.069,-.130,.042,.004,.069)
 for j in range(8):box('Inset',0,-.061+j*.004,-.098,.036,.0018,.004)
 cord('Inset',[(0,-.019,-.211),(0,-.064,-.164),(0,-.01,-.164)],.004)
 box('Mag',0,-.063,-.132,.030,.184,.043,.002)
 box('Mag',0,-.155,-.132,.035,.011,.052,.002)
 for s in (-1,1):
  for z in [-.148,-.115]:box('Ports',s*.015,-.102,z,.001,.09,.002)
 # Dark two-level receiver, continuous toothed rail and folding sights.
 outline('Carbon',[(-102,82),(-77,99),(-60,101),(229,101),(229,75),(207,64),(31,64),(30,81)],.042,edge=.002)
 outline('OliveMetal',[(36,81),(214,81),(214,29),(196,23),(43,23),(31,30)],.053,edge=.004)
 box('Carbon',0,.101,.08,.024,.004,.294)
 for j in range(30):box('Inset',0,.106,-.064+j*.0098,.028,.006,.006,.0007)
 for s in (-1,1):
  for j in range(3):
   box('Inset',s*.0266,.063,.070+.048*j,.001,.010,.044,.0005)
   box('Carbon',s*.022,.088,.097+.044*j,.003,.009,.033,.001)
  for j in range(5):box('Chamber',s*.0268,.067,.188+j*.0048,.001,.022,.002,.0003,.19)
  for z in (-.047,.216):
   box('Carbon',0,.11,z,.038,.011,.038,.001)
   outline('Carbon',[(z*1000-13,113),(z*1000-8,131),(z*1000+4,131),(z*1000+13,113)],.005,x=s*.012,edge=.001)
   pin('Chamber',s*.021,.11,z,.006,.005,True)
   pin('Bore',s*.024,.11,z,.002,.001,True)
 box('Carbon',0,.119,.216,.0024,.012,.004)
 pin('SightDot',0,.124,.213,.001,.001)
 box('Carbon',0,.117,-.047,.025,.006,.014)
 # Folding cocking lever on the left and separate vertical support grip.
 box('Bore',-.027,.047,.128,.002,.007,.153)
 box('Handle',-.039,.049,.176,.033,.011,.022,.004)
 outline('Handle',[(163,45),(182,48),(193,72),(192,84),(185,87),(167,81)],.022,x=-.056,edge=.004)
 for i in range(5):box('Handle',-.067,.056+.004*i,.177,.002,.002,.017)
 pin('Carbon',0,.068,.227,.021,.031)
 box('Carbon',0,.042,.222,.029,.042,.024,.003)
 outline('OliveMetal',[(200,31),(239,31),(236,-22),(241,-72),(236,-81),(203,-81),(201,-55),(205,-6)],.035,edge=.004)
 pin('Chamber',0,.019,.22,.009,.041,True)
 for s in (-1,1):box('Carbon',s*.017,-.041,.221,.002,.066,.023)
 for j in range(12):box('Inset',0,-.065+j*.0046,.202,.030,.002,.004)
 pin('Inset',0,.068,.264,.010,.055)
 for z in (.267,.276,.287,.318):pin('Chamber',0,.068,z,.015,.005)
 for j in range(8):
  a=j*math.pi/4
  pin('Carbon',.012*math.cos(a),.068+.012*math.sin(a),.303,.003,.030)
 pin('Bore',0,.068,.32,.010,.001)
 export(path)
