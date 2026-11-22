"""Present actual Player captures; do not retouch or synthesize game imagery."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root=Path(__file__).resolve().parents[1]
out=root/'Validation/VisualOverhaul'
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',26)
def panel(images,labels,destination,width=960,height=540):
    sheet=Image.new('RGB',(width*len(images),height+55),(20,25,33))
    draw=ImageDraw.Draw(sheet)
    for i,(picture,label) in enumerate(zip(images,labels)):
        sheet.paste(picture.resize((width,height),Image.Resampling.LANCZOS),(i*width,55))
        draw.text((i*width+18,12),label,font=font,fill=(240,244,248))
    sheet.save(out/destination,quality=95,subsampling=0)

old=root/'Validation/FarClarity/extreme/Validation/FarClarity'
new=out/'extreme-map0/Validation/FarClarity'
for name in ('01-street','02-distance','03-scope-distance'):
    panel([Image.open(old/(name+'.png')),Image.open(new/(name+'.png'))],
          ['此前 FarClarity：程序素材','本次 VisualOverhaul：真实 PBR 与新植被'],name+'-comparison.jpg')

folder=out/'regression/Validation/VisualOverhaul'
panel([Image.open(folder/(mode+'-08.png')).crop((420,230,820,430))
       for mode in ('none','taa-clear','taa-extreme','reference')],
      ['原生无 AA','清晰：超采样 + TAA','极限：超采样 + TAA','2 倍 + 4× MSAA 参考'],
      'taa-comparison.jpg',width=400,height=200)

panel([Image.open(out/f'extreme-map{m}/Validation/FarClarity/01-street.png') for m in range(3)],
      ['黎明海岛','赤沙荒漠','翡翠雨林'],'three-maps.jpg',width=768,height=432)
print('VISUAL_COMPARISONS_READY')
