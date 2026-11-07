from pathlib import Path
import json
from PIL import Image,ImageDraw
out=Path('Assets/_MirrorOfLife/Art/UI/Icons/Custom')
out.mkdir(parents=True,exist_ok=True)
# These are new code-authored vector icons. Original third-party images remain untouched.
white=(255,255,255,255); gray=(202,206,209,255); dark=(100,108,116,255)
def write_icon(name,svg,draw):
 (out/(name+'.svg')).write_text('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128">'+svg+'</svg>',encoding='utf8')
 im=Image.new('RGBA',(512,512)); d=ImageDraw.Draw(im)
 def poly(points,color=white):d.polygon([(x*4,y*4) for x,y in points],fill=color)
 def ellipse(box,color=white,width=0):
  b=tuple(v*4 for v in box)
  if width:d.ellipse(b,outline=color,width=width*4)
  else:d.ellipse(b,fill=color)
 def line(points,color=white,width=8):d.line([(x*4,y*4) for x,y in points],fill=color,width=width*4,joint='curve')
 draw(poly,ellipse,line,d)
 im.resize((128,128),Image.Resampling.LANCZOS).save(out/(name+'.png'))
write_icon('Icon_BubbleWand','<path d="M31 108L60 61" stroke="white" stroke-width="9" stroke-linecap="round"/><g fill="none" stroke="white"><circle cx="72" cy="41" r="23" stroke-width="8"/><circle cx="109" cy="16" r="7" stroke-width="4"/><circle cx="109" cy="65" r="9" stroke-width="5"/><circle cx="91" cy="91" r="5" stroke-width="4"/></g>',lambda p,e,l,d:(l([(31,108),(60,61)],width=9),e((26.5,103.5,35.5,112.5)),e((49,18,95,64),width=8),e((102,9,116,23),width=4),e((100,56,118,74),width=5),e((86,86,96,96),width=4)))
bat=[(17,108),(25,116),(41,100),(45,94),(105,39),(112,29),(111,21),(106,16),(99,16),(92,21),(36,86),(32,91)]
write_icon('Icon_BaseballBat','<path fill="white" d="M17 108L25 116L41 100L45 94L105 39L112 29L111 21L106 16L99 16L92 21L36 86L32 91Z"/><path d="M28 98L35 105M33 92L40 99" stroke="#caced1" stroke-width="3"/>',lambda p,e,l,d:(p(bat),l([(28,98),(35,105)],gray,3),l([(33,92),(40,99)],gray,3)))
# Crook handle approximated with a high-resolution arc; thick capped stroke forms a walking cane.
def cane(p,e,l,d):
 d.arc((31*4,15*4,91*4,73*4),180,360,fill=white,width=11*4)
 l([(36,44),(36,110)],width=11);e((30.5,104.5,41.5,115.5))
 l([(86,44),(86,56)],width=11);e((80.5,50.5,91.5,61.5))
 p([(29,109),(43,109),(43,117),(29,117)],gray)
write_icon('Icon_Cane','<path d="M36 110V44C36 12 86 12 86 44V56" fill="none" stroke="white" stroke-width="11" stroke-linecap="round"/><path fill="#caced1" d="M29 109H43V117H29Z"/>',cane)
body=[(13,42),(109,32),(119,83),(23,96)]; screen=[(43,44),(83,40),(89,77),(49,82)]
def gba(p,e,l,d):
 p(body);p(screen,gray)
 p([(47,48),(80,45),(84,72),(52,77)],dark)
 p([(25,58),(31,57),(32,65),(40,64),(41,70),(33,71),(34,79),(28,80),(27,72),(19,73),(18,67),(26,66)],dark)
 e((95,49,104,58),dark);e((102,62,111,71),dark)
 p([(51,86),(62,85),(63,88),(52,89)],gray);p([(68,84),(79,83),(80,86),(69,87)],gray)
write_icon('Icon_GameConsole','<path fill="white" d="M13 42L109 32L119 83L23 96Z"/><path fill="#caced1" d="M43 44L83 40L89 77L49 82Z"/><path fill="#646c74" d="M47 48L80 45L84 72L52 77Z M25 58L31 57L32 65L40 64L41 70L33 71L34 79L28 80L27 72L19 73L18 67L26 66Z"/><g fill="#646c74"><circle cx="99.5" cy="53.5" r="4.5"/><circle cx="106.5" cy="66.5" r="4.5"/></g><path fill="#caced1" d="M51 86L62 85L63 88L52 89Z M68 84L79 83L80 86L69 87Z"/>',gba)
base='Assets/_MirrorOfLife/Art/UI/Icons/ThirdParty/Kenney/ItemIcons/White/genericItem_white_'
custom='Assets/_MirrorOfLife/Art/UI/Icons/Custom/'
mapping={'bubble_wand':custom+'Icon_BubbleWand.png','game_console':custom+'Icon_GameConsole.png','lighter':base+'099.png','suitcase':base+'142.png','work_suitcase':base+'141.png','baseball_bat':custom+'Icon_BaseballBat.png','mouse':base+'058.png','book':base+'033.png','work_documents':base+'036.png','company_key':base+'155.png','student_weight_1':base+'035.png','student_weight_2':base+'035.png','student_weight_3':base+'035.png','student_weight':base+'035.png','cane':custom+'Icon_Cane.png','test_token':base+'160.png'}
Path('Documentation/Verification/IconHudIntegration_20261031/ItemMap.json').write_text(json.dumps(mapping,ensure_ascii=False,indent=2),encoding='utf8')
(out/'Source.txt').write_text('Project-authored companion inventory icons.\nBubble wand, baseball bat, cane and GBA-style handheld have no exact match in the imported Generic Items pack.\nThese four SVG vectors and their PNG rasters are authored for this project. Original Kenney images are unchanged.\nStyle: white silhouette / light gray detail on transparent background.\n',encoding='utf8')
# Review sheet for the selected mappings; this is a QA artifact only.
from PIL import ImageFont
sheet=Image.new('RGB',(6*150,3*160),(34,39,44)); dr=ImageDraw.Draw(sheet)
for i,(key,path) in enumerate(mapping.items()):
 im=Image.open(path).convert('RGBA'); im.thumbnail((110,110)); x=i%6*150+(150-im.width)//2;y=i//6*160+8
 sheet.paste(im,(x,y),im); dr.text((i%6*150+6,i//6*160+130),key,fill='white')
sheet.save('Documentation/Verification/IconHudIntegration_20261031/InventorySpriteSelection.png')
print(json.dumps({'customIcons':4,'mappedIds':len(mapping)}))
