#!/usr/bin/env python3
"""Gera o icone de gabinete de computador do lancador do USBWebServer.

Uso (opcional, antes de compilar):
    pip install Pillow
    python gerar-icone.py

Gera, nesta mesma pasta:
    usbwebserver.ico       icone multi-tamanho (16 a 256 px), fundo transparente
    usbwebserver-icon.png  previa grande (512 px)

Os arquivos binarios nao ficam no repositorio; este script os recria.
Sem o .ico o projeto tambem compila (o icone e condicional), so fica
com o icone padrao do Windows.
"""

import os

from PIL import Image, ImageDraw, ImageFilter

S = 1024  # desenho em alta resolucao, reduzido depois com suavizacao

NAVY = (13, 42, 84, 255)       # azul-marinho
BLUE = (24, 96, 178, 255)      # azul
LIGHT = (88, 164, 232, 255)    # azul-claro
TEAL = (20, 184, 166, 255)     # verde-agua
GREEN = (46, 204, 113, 255)    # verde do botao de ligar
DARK = (8, 26, 52, 255)        # detalhes escuros
WHITE = (255, 255, 255, 255)


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(4))


def rounded(draw, box, radius, fill):
    draw.rounded_rectangle(box, radius=radius, fill=fill)


def draw_icon():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Gabinete (torre): corpo com degrade vertical azul-marinho -> azul
    body = (272, 72, 752, 952)
    gradient = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gradient)
    for y in range(body[1], body[3]):
        t = (y - body[1]) / (body[3] - body[1])
        gd.line([(body[0], y), (body[2], y)], fill=lerp(BLUE, NAVY, t))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle(body, radius=64, fill=255)
    img.paste(gradient, (0, 0), mask)
    d = ImageDraw.Draw(img)

    # Contorno do gabinete
    d.rounded_rectangle(body, radius=64, outline=(6, 20, 42, 255), width=10)

    # Faixa verde-agua no topo (recortada pelo formato do gabinete)
    stripe = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(stripe).rectangle((body[0], 196, body[2], 232), fill=TEAL)
    img.paste(stripe, (0, 0), Image.composite(
        stripe.split()[3], Image.new("L", (S, S), 0), mask))
    d = ImageDraw.Draw(img)

    # Baias de drive
    for i in range(2):
        y = 240 + i * 110
        rounded(d, (400, y, 692, y + 72), 18, DARK)
        d.rectangle((640, y + 28, 676, y + 44), fill=LIGHT)

    # Ventoinha (circulo com pas)
    cx, cy, r = 546, 640, 108
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=DARK)
    d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=LIGHT, width=8)
    for angle in range(0, 360, 60):
        import math

        x = cx + int((r - 26) * math.cos(math.radians(angle)))
        y = cy + int((r - 26) * math.sin(math.radians(angle)))
        d.line([(cx, cy), (x, y)], fill=LIGHT, width=20)
    d.ellipse((cx - 30, cy - 30, cx + 30, cy + 30), fill=LIGHT)

    # Portas USB
    for i in range(2):
        x = 430 + i * 110
        rounded(d, (x, 800, x + 76, 836), 10, DARK)
        d.rectangle((x + 12, 812, x + 64, 824), fill=TEAL)

    # Botao de ligar verde aceso, com brilho
    glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd2 = ImageDraw.Draw(glow)
    gd2.ellipse((596, 76, 724, 204), fill=(46, 204, 113, 110))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(28)))
    d = ImageDraw.Draw(img)
    d.ellipse((616, 96, 704, 184), fill=GREEN, outline=WHITE, width=8)
    # simbolo de power
    d.arc((638, 112, 682, 162), start=-60, end=240, fill=WHITE, width=9)
    d.line([(660, 104), (660, 140)], fill=WHITE, width=9)

    return img


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    icon = draw_icon()

    preview = icon.resize((512, 512), Image.LANCZOS)
    preview.save(os.path.join(here, "usbwebserver-icon.png"))

    sizes = [(16, 16), (24, 24), (32, 32), (48, 48),
             (64, 64), (128, 128), (256, 256)]
    icon.save(os.path.join(here, "usbwebserver.ico"), format="ICO", sizes=sizes)
    print("Pronto: usbwebserver.ico e usbwebserver-icon.png gerados.")


if __name__ == "__main__":
    main()
