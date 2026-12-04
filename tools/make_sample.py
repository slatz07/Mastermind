"""Rebuild the included demonstration deck (development only: Pillow and python-pptx)."""
from pathlib import Path
from io import BytesIO
import math
from PIL import Image, ImageDraw, ImageFont
from pptx import Presentation
from pptx.util import Inches

root = Path(__file__).resolve().parents[1]
fonts = Path("C:/Windows/Fonts")
def face(name, size):
    return ImageFont.truetype(str(fonts / name), size)

def sheet(index, title, subtitle, background, ink, accent):
    im = Image.new("RGB", (1600, 900), background)
    d = ImageDraw.Draw(im)
    d.line((74, 113, 1526, 113), fill=accent, width=2)
    d.text((76, 49), "COGNITION LAB    /    STUDY ATLAS", font=face("segoeuib.ttf", 24), fill=ink)
    d.text((1382, 49), f"0{index}   /   03", font=face("segoeui.ttf", 24), fill=ink)
    if index == 1:
        # Connections weave through a field of phase-shifted curves.
        for j in range(25):
            pts=[]
            for t in range(240):
                a=t*2*math.pi/239
                r=222 + 22*math.sin(3*a+j*.10)
                pts.append((1147+math.cos(a)*r + j*3.7, 452+math.sin(a)*r*.91 + 53*math.sin(a*2+j*.16)))
            d.line(pts,fill=accent,width=3)
    elif index == 2:
        for j in range(18):
            x=1128+j*6
            d.ellipse((x-210+j*4,225+j*5,x+210-j*4,672-j*5),outline=accent,width=4)
        d.line((846,451,1485,451), fill=ink,width=4)
        for x in (917,1234,1458): d.ellipse((x-11,440,x+11,462),fill=ink)
    else:
        for j in range(14):
            pts=[(850+t*3,440+100*math.sin(t*.029+j*.24)+j*9) for t in range(220)]
            d.line(pts, fill=accent, width=4)
    d.multiline_text((75,246), title, font=face("georgia.ttf", 106), fill=ink, spacing=1)
    d.text((81,676),subtitle,font=face("segoeui.ttf",32),fill=ink)
    d.line((76,796,1524,796),fill=accent,width=2)
    d.text((78,821),"RESEARCH SEMINAR",font=face("segoeuib.ttf",22),fill=ink)
    return im

slides = [
    ("Working memory", "Working\nmemory", "Holding a thought in mind", "#742436", "#FFF7ED", "#D88187",
     "Try holding a short sequence in mind while completing another task. What changes when attention shifts?"),
    ("Selective attention", "Selective\nattention", "Choosing what matters", "#EDE5D7", "#342D2D", "#AF635F",
     "Compare a quiet study session with a distracted one. Record observations before drawing conclusions."),
    ("Retrieval cues", "Retrieval\ncues", "Finding the thread again", "#33474C", "#F7F3E8", "#94BDB4",
     "Use a familiar cue to recall a prior thought. Follow the links on the board to compare examples.")
]
deck=Presentation()
deck.slide_width=Inches(13.333333)
deck.slide_height=Inches(7.5)
for i,(name,title,subtitle,bg,ink,accent,notes) in enumerate(slides,1):
    raster=BytesIO()
    sheet(i,title,subtitle,bg,ink,accent).save(raster,"JPEG",quality=94,subsampling=0)
    slide=deck.slides.add_slide(deck.slide_layouts[6])
    slide._element.cSld.set("name", name)
    slide.shapes.add_picture(raster,0,0,width=deck.slide_width,height=deck.slide_height)
    slide.notes_slide.notes_text_frame.text=notes
deck.core_properties.title="Working memory • Research seminar"
deck.core_properties.author="Mastermind"
(root/"samples").mkdir(exist_ok=True)
deck.save(root/"samples"/"Working-memory.pptx")
