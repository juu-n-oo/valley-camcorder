"""Original painted shop lettering, drawn on a compact 9x11 sign grid."""
import math
# Positive down grid. Left/top and right/bottom glyph boxes follow syllable anatomy.
STROKES={
 'ㄱ':('008086',),'ㄴ':('000686',),'ㄷ':('80000686',),
 'ㄹ':('008083030686',),'ㅁ':('0080860600',),'ㅂ':('00068680','0383'),
 'ㅅ':('40421506','427586'),'ㅇ':('206082846626040220',),
 'ㅈ':('0080','404206','4286'),'ㅊ':('2050','0282','424306','4386'),
 'ㅋ':('008086','0383'),'ㅌ':('80000686','0383'),'ㅍ':('0080','0686','2026','6066'),
 'ㅎ':('3050','0282','236374756626151423'),
 'ㅏ':('0006','0383'),'ㅓ':('8086','0383'),'ㅐ':('0006','0383','8086'),
 'ㅣ':('4046',),'ㅗ':('0686','4046'),'ㅜ':('0080','4046'),'ㅡ':('0383',),'ㅛ':('0686','2026','6066'),
 'ㅕ':('8086','0282','0484'),'ㅔ':('4046','0343','8086'),
 'ㅖ':('0006','0242','0444','4046','8086'),
 'ㅑ':('0006','0282','0484'),'ㅠ':('0080','2026','6066'),
 'ㅃ':('00063630','0333','50568680','5383'),
}
CHO='ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ'
JUNG='ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ'
JONG=' ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ'
def sign_ko(p,msg,c,x,y,z,h,space=1.08):
    for i,char in enumerate(msg):
        if char==' ':continue
        v=ord(char)-0xAC00
        onset=CHO[v//588];middle=JUNG[(v//28)%21];final=JONG[v%28]
        def letter(symbol,u,r,w,t):
            for poly in STROKES[symbol]:
                seq=list(zip(*[iter(map(int,poly))]*2))
                # Read from the +Z side of each enamel plate. Screen right
                # is local -X. Reverse both advance and individual strokes.
                spots=[(x-h*((i-(len(msg)-1)*.5)*space+(u+s*w/8-4.5)*.091),
                        y+h*(.5-(r+v*t/6)/11)) for s,v in seq]
                for (a,b),(d,e) in zip(spots[:-1],spots[1:]):
                    dx=d-a;dy=e-b
                    radius=h*.047
                    length=math.hypot(dx,dy)
                    sx=dx/length*radius;sy=dy/length*radius
                    p.face([(a-sx+sy,b-sy-sx,z),(d+sx+sy,e+sy-sx,z),
                            (d+sx-sy,e+sy+sx,z),(a-sx-sy,b-sy+sx,z)],c)
        height=6 if final!=' ' else 9.65
        if middle in 'ㅘㅝ':
            letter(onset,.52,.25,4.17,height*.514)
            letter('ㅗ' if middle=='ㅘ' else 'ㅜ',.145,height*.53+1.13,5.42,height*.47-.71)
            letter('ㅏ' if middle=='ㅘ' else 'ㅓ',6.41,.41,2.25,height-.19)
        elif middle in 'ㅗㅜㅡㅛㅠ':
            letter(onset,1,.22,7,height*.53)
            letter(middle,.23,height*.53+1.17,8.54,height*.47-.66)
        else:
            letter(onset,.42,.73,4.64,height-1.09)
            letter(middle,6.51,.37,2.21,height-.031)
        if final!=' ':letter(final,1,7.59,7,2.87)
