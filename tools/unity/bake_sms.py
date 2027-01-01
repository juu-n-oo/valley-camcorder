from pathlib import Path
import re,struct,sys
from PIL import Image,ImageFont,ImageDraw
# Extra LCD repertoire from ValleyPhonePages and every Cheonjiin
# intermediate in ValleyPhoneTexts. Keep the previous inbox at the front
# of Dots.bytes. Regenerate from the checked-in Messages.txt with
# C:/Windows/Fonts/malgunbd.ttf at the original 15-pixel size.
INTRO_DOTS=(
    ' ()./0123456789:?^ㄱㄲㄴㄷㅁㅂㅃㅅㅇㅈㅉㅊㅋㅌㅎㆍ가간'
    '갇감강거검겆게고구그글금긍기길깆까깐끼나낙난날내낸냇냈냏냐너누눈뉴느는늕'
    '늘니닉다달답데도돔동돼되두둔드든들디딘딩라랃람랑래럼렇려력련렬로록름리마'
    '만말망메며면몇목문미민밀받번보봐봦뵈빠빳빻삐사삳삿새색서소송수숫숳스습시'
    '써쓰아안알압앞야얘얙어얻엄업없었엉에여오온올요용월은이인읻일입잇있잏자잖'
    '잠잡잢잣장잦저전접제젯조족좀종주준줄줅중줘즈지직진짅집짜찌차착취타탁터테'
    '토티하한함항핮해했호화확후히힘힝'
)

def bake(src,out,font):
    msgs=re.findall(r'문자메시지 \d\d [^\n]+\n-+\s*\n(.*?)\n-+',Path(src).read_text('utf-8-sig'),re.S)
    if not msgs and Path(src).name=='Messages.txt':
        msgs=Path(src).read_text('utf-8-sig').split('\n\n')
    assert len(msgs)==10,len(msgs)
    body='\n\n'.join(re.sub(r'\n+','\n',m.strip()) for m in msgs)
    print(body[:130],len(body))
    if Path(src).resolve()!=(out/'Messages.txt').resolve():
        (out/'Messages.txt').write_text(body,encoding='utf8')
    f=ImageFont.truetype(font,15)
    with (out/'Dots.bytes').open('wb') as fp:
        original=set(body+'문자읽기보낸이엄마답장메뉴오전후월화수목금토일0123456789.:()/ ')-{'\n'}
        for c in sorted(original)+sorted(set(INTRO_DOTS)-original):
            im=Image.new('L',(18,20))
            ImageDraw.Draw(im).text((0,-1),c,font=f,fill=255)
            fp.write(struct.pack('<HB',ord(c),round(f.getlength(c)))+im.tobytes())
if __name__=='__main__':
    bake(sys.argv[1],Path(sys.argv[2]),sys.argv[3])