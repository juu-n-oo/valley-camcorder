from pathlib import Path
import re,struct,sys
from PIL import Image,ImageFont,ImageDraw
def bake(src,out,font):
    msgs=re.findall(r'문자메시지 \d\d [^\n]+\n-+\s*\n(.*?)\n-+',Path(src).read_text('utf-8-sig'),re.S)
    assert len(msgs)==10,len(msgs)
    body='\n\n'.join(re.sub(r'\n+','\n',m.strip()) for m in msgs)
    print(body[:130],len(body))
    (out/'Messages.txt').write_text(body,encoding='utf8')
    f=ImageFont.truetype(font,15)
    with (out/'Dots.bytes').open('wb') as fp:
        for c in sorted(set(body+'문자읽기보낸이엄마답장메뉴오전후월화수목금토일0123456789.:()/ ')-{'\n'}):
            im=Image.new('L',(18,20))
            ImageDraw.Draw(im).text((0,-1),c,font=f,fill=255)
            fp.write(struct.pack('<HB',ord(c),round(f.getlength(c)))+im.tobytes())
if __name__=='__main__':
    bake(sys.argv[1],Path(sys.argv[2]),sys.argv[3])