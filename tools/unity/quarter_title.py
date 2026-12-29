"""Bitmap letterforms for the tape map selector. Original 16-row Hangul
glyphs. Keep the title legible on players without a system CJK fallback."""
from pathlib import Path
from PIL import Image, ImageDraw
marks = {
'윗':[
'  ####     ## ',
' ##  ##    ## ',
' ##  ##    ## ',
'  ####     ## ',
'           ## ',
'#########  ## ',
'#########  ## ',
'    ##     ## ',
'    ##     ## ',
'              ',
'      ##      ',
'      ##      ',
'     ####     ',
'   ###  ###   ',
' ###      ### ',
' ##        ## '],
'동':[
' ###########  ',
' ###########  ',
' ##           ',
' ##           ',
' ###########  ',
' ###########  ',
'      ##      ',
'############# ',
'############# ',
'              ',
'   #######    ',
'  ###   ###   ',
' ##       ##  ',
' ##       ##  ',
'  ###   ###   ',
'   #######    '],
'네':[
'       ##  ## ',
'       ##  ## ',
'##     ##  ## ',
'##     ##  ## ',
'##     ##  ## ',
'##     ##  ## ',
'##  #####  ## ',
'##  #####  ## ',
'##     ##  ## ',
'##     ##  ## ',
'##     ##  ## ',
'###### ##  ## ',
'###### ##  ## ',
'       ##  ## ',
'       ##  ## ',
'       ##  ## '],
'아':[
'         ##   ',
'         ##   ',
'  ####   ##   ',
' ######  ##   ',
'##    ## ##   ',
'##    ## ##   ',
'##    ## #####',
'##    ## #####',
'##    ## ##   ',
'##    ## ##   ',
'##    ## ##   ',
' ######  ##   ',
'  ####   ##   ',
'         ##   ',
'         ##   ',
'         ##   '],
'랫':[
'###### ##  ## ',
'###### ##  ## ',
'    ## ##  ## ',
'###### ###### ',
'###### ###### ',
'##     ##  ## ',
'###### ##  ## ',
'###### ##  ## ',
'       ##  ## ',
'              ',
'      ##      ',
'      ##      ',
'     ####     ',
'   ###  ###   ',
' ###      ### ',
' ##        ## '],
',':['    ']*13+[' ###','  ##',' ## '],
' ':['   ']*16
}

def create(path):
    line='윗동네, 아랫동네'
    width=sum(len(marks[k][0])+2 for k in line)
    tex=Image.new('RGBA',(width+2,19),(255,255,255,0))
    pen=ImageDraw.Draw(tex)
    offset=2
    for k in line:
        for y,row in enumerate(marks[k]):
            for x,c in enumerate(row):
                if c=='#':pen.point((x+offset,y+1),fill='#ffffff')
        offset+=len(marks[k][0])+2
    tex.resize((tex.width*4,tex.height*4),Image.Resampling.NEAREST).save(path)
if __name__=='__main__':
    create(Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/ValleyTape/QuarterTitle.png')
