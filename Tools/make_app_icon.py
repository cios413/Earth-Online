from PIL import Image
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Assets", "Resources", "CartoonJelly", "AlienFace.png")
OUT = os.path.join(ROOT, "Assets", "Editor", "AppIcon.png")

SIZE = 512
BG = (0x14, 0x10, 0x1B, 255)  # 深紫黑底 #14101B

face = Image.open(SRC).convert("RGBA")
fit = int(SIZE * 0.84)
face.thumbnail((fit, fit), Image.LANCZOS)

canvas = Image.new("RGBA", (SIZE, SIZE), BG)
x = (SIZE - face.width) // 2
y = (SIZE - face.height) // 2
canvas.paste(face, (x, y), face)

canvas.convert("RGB").save(OUT, "PNG")
print("OK", OUT, canvas.size)
