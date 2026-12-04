"""Generate the editable import exercise and its matching reference PDF."""
from pathlib import Path

from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.util import Pt
from reportlab.lib.colors import HexColor
from reportlab.pdfgen.canvas import Canvas


def make_sample(directory):
    width, height = 960, 540
    deck = Presentation()
    deck.slide_width, deck.slide_height = Pt(width), Pt(height)
    deck.core_properties.title = "Recall cues"
    deck.core_properties.author = "Mastermind"
    pdf = Canvas(str(directory / "Recall-cues.pdf"), pagesize=(width, height), invariant=True)
    pdf.setTitle("Recall cues")
    pdf.setAuthor("Mastermind")

    pages = [
        ("Cue", "What helped you remember?", "Describe a cue that helped you recall a detail.", "753446"),
        ("Recall", "Which detail came back first?", "Compare the recalled detail with the original cue.", "31585B"),
    ]
    for title, question, notes, accent in pages:
        slide = deck.slides.add_slide(deck.slide_layouts[6])
        slide._element.cSld.set("name", title)
        slide.notes_slide.notes_text_frame.text = notes

        def rectangle(x, y, w, h, color):
            shape = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, Pt(x), Pt(y), Pt(w), Pt(h))
            shape.fill.solid()
            shape.fill.fore_color.rgb = RGBColor.from_string(color)
            shape.line.fill.background()
            pdf.setFillColor(HexColor("#" + color))
            pdf.rect(x, height-y-h, w, h, stroke=0, fill=1)

        def text(x, y, size, value, color):
            shape = slide.shapes.add_textbox(Pt(x), Pt(y), Pt(width-x-20), Pt(size*1.6))
            frame = shape.text_frame
            frame.margin_left = frame.margin_top = frame.margin_right = frame.margin_bottom = 0
            paragraph = frame.paragraphs[0]
            paragraph.text = value
            paragraph.font.name, paragraph.font.size = "Arial", Pt(size)
            paragraph.font.color.rgb = RGBColor.from_string(color)
            pdf.setFillColor(HexColor("#" + color))
            pdf.setFont("Helvetica", size)
            pdf.drawString(x, height-y-size, value)

        rectangle(0, 0, width, height, "FAF5EB")
        rectangle(0, 0, 19, height, accent)
        rectangle(72, 115, 810, 3, accent)
        text(72, 66, 20, "COGNITION LAB", accent)
        text(68, 176, 84, title, accent)
        text(75, 320, 32, question, "29262A")
        pdf.showPage()
    pdf.save()
    deck.save(directory / "Recall-cues.pptx")


if __name__ == "__main__":
    make_sample(Path(__file__).resolve().parents[1] / "samples")
