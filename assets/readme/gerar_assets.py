"""Gera os SVGs do README (tema claro e escuro).

Os desenhos do mouse e do teclado são lidos direto de Battray.Tray/DeviceIcons.cs,
então o README sempre mostra os mesmos pixels que o app desenha.

    python assets/readme/gerar_assets.py
"""
import re
from pathlib import Path

AQUI = Path(__file__).resolve().parent
RAIZ = AQUI.parent.parent
FONTE = "'Segoe UI',system-ui,-apple-system,Helvetica,Arial,sans-serif"
MONO = "'Cascadia Code',Consolas,'SF Mono',Menlo,monospace"

# Mesmas cores do app (DeviceIcons.cs)
VERDE, AMARELO, VERMELHO, AZUL, CINZA = "#4FD792", "#FFC04D", "#FF6B6B", "#5AB4FF", "#888780"

TEMAS = {
    "dark": dict(fundo="#0B1426", grade="#15284A", borda="#1E3A66", card="#101F38", card2="#0D1A31",
                 texto="#E8F1FD", suave="#9DBCE8", barra="#1C1C1F", barra_txt="#FFFFFF", barra_borda="#2A2A2E"),
    "light": dict(fundo="#F5F9FF", grade="#E2EBF9", borda="#D6E4F7", card="#FFFFFF", card2="#EEF4FF",
                  texto="#0F1E3A", suave="#475569", barra="#EEEEEF", barra_txt="#1E1E1E", barra_borda="#D8D8DC"),
}


def glifo(nome):
    src = (RAIZ / "Battray.Tray" / "DeviceIcons.cs").read_text(encoding="utf-8")
    corpo = re.search(r"string\[\] " + nome + r" =\s*\[(.*?)\];", src, re.S).group(1)
    linhas = []
    for txt, vazio in re.findall(r'"([.#]{16})"|(Empty)', corpo):
        linhas.append(txt if txt else "." * 16)
    return linhas


MOUSE, TECLADO = glifo("MouseParts"), glifo("KeyboardParts")


def pixels(linhas, x, y, escala, cor):
    out = []
    for j, linha in enumerate(linhas):
        for i, c in enumerate(linha):
            if c == "#":
                out.append(f'<rect x="{x + i * escala}" y="{y + j * escala}" width="{escala}" height="{escala}" fill="{cor}"/>')
    return "".join(out)


def fundo(t, w, h):
    return f"""<defs>
 <pattern id="grid" width="40" height="40" patternUnits="userSpaceOnUse"><path d="M40 0H0V40" fill="none" stroke="{t['grade']}" stroke-width="1"/></pattern>
 <radialGradient id="fade" cx="50%" cy="40%" r="75%"><stop offset="0" stop-color="#fff" stop-opacity="1"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient>
 <mask id="gm"><rect width="{w}" height="{h}" fill="url(#fade)"/></mask>
 <filter id="blur" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="70"/></filter>
 <linearGradient id="titulo" x1="0" x2="1"><stop stop-color="{VERDE}"/><stop offset=".5" stop-color="{AMARELO}"/><stop offset="1" stop-color="{VERMELHO}"/>
  <animateTransform attributeName="gradientTransform" type="translate" values="-0.4 0;0.4 0;-0.4 0" dur="8s" repeatCount="indefinite"/></linearGradient>
 <clipPath id="card"><rect width="{w}" height="{h}" rx="24"/></clipPath>
</defs>
<g clip-path="url(#card)">
 <rect width="{w}" height="{h}" fill="{t['fundo']}"/>
 <g opacity=".40" filter="url(#blur)">
  <circle cx="{w - 220}" cy="90" r="170" fill="{VERDE}"><animate attributeName="cx" values="{w - 220};{w - 320};{w - 220}" dur="14s" repeatCount="indefinite"/></circle>
  <circle cx="260" cy="{h}" r="150" fill="#2379E8"><animate attributeName="cx" values="260;400;260" dur="16s" repeatCount="indefinite"/></circle>
  <circle cx="{w // 2 + 100}" cy="{h - 40}" r="120" fill="{AMARELO}"><animate attributeName="cy" values="{h - 40};{h - 120};{h - 40}" dur="12s" repeatCount="indefinite"/></circle>
 </g>
 <rect width="{w}" height="{h}" fill="url(#grid)" mask="url(#gm)"/>
</g>
<rect x=".5" y=".5" width="{w - 1}" height="{h - 1}" rx="24" fill="none" stroke="{t['borda']}"/>"""


def barrinha(t, x, y, itens, relogio=True, escala=2):
    """Imita a barra de tarefas do Windows com a barrinha do app ao lado do relógio."""
    h = 48 * escala // 2 + 8
    partes = [f'<rect x="{x}" y="{y}" width="560" height="{h}" rx="12" fill="{t["barra"]}" stroke="{t["barra_borda"]}"/>']
    cx = x + 24
    for tipo, pct, cor in itens:
        partes.append(pixels(MOUSE if tipo == "mouse" else TECLADO, cx, y + (h - 16 * escala) // 2, escala, cor))
        cx += 16 * escala + 10
        partes.append(f'<text x="{cx}" y="{y + h // 2 + 8}" font-family="{FONTE}" font-size="22" font-weight="600" fill="{cor}">{pct}</text>')
        cx += 70
    if relogio:
        # setinha, wi-fi, som e relógio, só de enfeite
        rx = x + 560 - 200
        partes.append(f'<text x="{rx}" y="{y + h // 2 + 7}" font-family="{FONTE}" font-size="18" fill="{t["barra_txt"]}" opacity=".8">⌃</text>')
        partes.append(f'<path d="M{rx + 40} {y + h // 2 + 2} q12 -12 24 0 M{rx + 45} {y + h // 2 + 7} q7 -7 14 0" stroke="{t["barra_txt"]}" stroke-width="2.4" fill="none" opacity=".8"/>')
        partes.append(f'<circle cx="{rx + 52}" cy="{y + h // 2 + 11}" r="2.2" fill="{t["barra_txt"]}" opacity=".8"/>')
        partes.append(f'<path d="M{rx + 80} {y + h // 2 - 3} h6 l7 -6 v20 l-7 -6 h-6z" fill="{t["barra_txt"]}" opacity=".8"/>')
        partes.append(f'<text x="{x + 545}" y="{y + h // 2 - 3}" text-anchor="end" font-family="{FONTE}" font-size="14" fill="{t["barra_txt"]}">14:32</text>')
        partes.append(f'<text x="{x + 545}" y="{y + h // 2 + 16}" text-anchor="end" font-family="{FONTE}" font-size="12" fill="{t["barra_txt"]}" opacity=".75">18/12/2026</text>')
    return "".join(partes)


def hero(t):
    w, h = 1200, 430
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" '
         f'aria-label="Bateria Mouse e Teclado: a bateria do mouse e do teclado sem fio ao lado do relógio do Windows." '
         f'xml:space="preserve" style="white-space:pre">', fundo(t, w, h)]
    s.append(f'<g font-family="{FONTE}">')
    s.append(f'<circle cx="70" cy="74" r="5" fill="{VERDE}"><animate attributeName="r" values="5;8;5" dur="2s" repeatCount="indefinite"/>'
             f'<animate attributeName="opacity" values="1;.35;1" dur="2s" repeatCount="indefinite"/></circle>')
    s.append(f'<text x="86" y="79" font-size="13" letter-spacing="3" fill="{t["suave"]}">WINDOWS · .NET 8 · SEM DRIVER DO FABRICANTE</text>')
    s.append(f'<text x="64" y="150" font-size="64" font-weight="800" fill="{t["texto"]}" letter-spacing="-1.5">Bateria <tspan fill="url(#titulo)">Mouse</tspan></text>')
    s.append(f'<text x="64" y="222" font-size="64" font-weight="800" fill="{t["texto"]}" letter-spacing="-1.5">&amp; <tspan fill="url(#titulo)">Teclado</tspan></text>')
    s.append('</g>')
    s.append(f'<text x="64" y="280" font-family="{MONO}" font-size="20" fill="#5DB7FF">&gt; a bateria dos seus sem fio, ao lado do relógio</text>')
    # selos
    x = 64
    for rot in ["Mouse", "Teclado", "Fone", "Controle", "2.4 GHz + Bluetooth"]:
        lw = len(rot) * 8 + 28
        s.append(f'<rect x="{x}" y="318" width="{lw}" height="34" rx="17" fill="{t["card2"]}" stroke="{t["borda"]}"/>'
                 f'<text x="{x + 14}" y="340" font-family="{FONTE}" font-size="14" fill="{t["texto"]}">{rot}</text>')
        x += lw + 10
    # janela flutuando com a barrinha e o nível mudando
    s.append('<g><animateTransform attributeName="transform" type="translate" values="0 0;0 -10;0 0" dur="6s" repeatCount="indefinite"/>')
    s.append(f'<rect x="720" y="96" width="420" height="180" rx="16" fill="{t["card"]}" stroke="{t["borda"]}"/>')
    s.append(f'<text x="744" y="130" font-family="{FONTE}" font-size="14" fill="{t["suave"]}">Na barra de tarefas</text>')
    # três estados que se alternam
    estados = [(("mouse", "92%", VERDE), ("teclado", "54%", AMARELO)),
               (("mouse", "61%", AMARELO), ("teclado", "18%", VERMELHO)),
               (("mouse", "85%", VERDE), ("teclado", "carreg.", AZUL))]
    n = len(estados)
    for k, est in enumerate(estados):
        vals = ";".join("1" if i == k else "0" for i in range(n)) + (";1" if k == 0 else ";0")
        s.append(f'<g opacity="{1 if k == 0 else 0}"><animate attributeName="opacity" values="{vals}" '
                 f'keyTimes="{";".join(f"{i / n:.3f}" for i in range(n))};1" calcMode="discrete" dur="9s" repeatCount="indefinite"/>')
        s.append(f'<g transform="translate(744 150) scale(.66)">{barrinha(t, 0, 0, est)}</g></g>')
    s.append(f'<text x="744" y="226" font-family="{FONTE}" font-size="14" fill="{t["suave"]}">Verde 70–100% · Amarelo 30–69%</text>')
    s.append(f'<text x="744" y="250" font-family="{FONTE}" font-size="14" fill="{t["suave"]}">Vermelho abaixo de 30% · Azul carregando</text>')
    s.append('</g></svg>')
    return "".join(s)


def cores(t):
    w, h = 1200, 250
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" '
         f'aria-label="Cores: verde de 70 a 100%, amarelo de 30 a 69%, vermelho abaixo de 30%, azul carregando, cinza sem leitura." '
         f'xml:space="preserve" style="white-space:pre">',
         f'<rect x=".5" y=".5" width="{w - 1}" height="{h - 1}" rx="24" fill="{t["fundo"]}" stroke="{t["borda"]}"/>']
    itens = [("Cheia", "70 a 100%", VERDE), ("Na metade", "30 a 69%", AMARELO), ("Acabando", "abaixo de 30%", VERMELHO),
             ("Carregando", "mouse e controle", AZUL), ("Sem leitura", "desligado / longe", CINZA)]
    cw = (w - 40 - 4 * 16) / 5
    for i, (nome, faixa, cor) in enumerate(itens):
        x = 20 + i * (cw + 16)
        s.append(f'<rect x="{x:.0f}" y="20" width="{cw:.0f}" height="{h - 40}" rx="16" fill="{t["card"]}" stroke="{t["borda"]}"/>')
        s.append(pixels(MOUSE, int(x + cw / 2 - 74), 46, 4, cor))
        s.append(pixels(TECLADO, int(x + cw / 2 + 10), 46, 4, cor))
        s.append(f'<text x="{x + cw / 2:.0f}" y="{h - 70}" text-anchor="middle" font-family="{FONTE}" font-size="20" font-weight="700" fill="{t["texto"]}">{nome}</text>')
        s.append(f'<text x="{x + cw / 2:.0f}" y="{h - 44}" text-anchor="middle" font-family="{FONTE}" font-size="15" fill="{t["suave"]}">{faixa}</text>')
    s.append('</svg>')
    return "".join(s)


def fluxo(t):
    """Diagrama simples: de onde vem cada número."""
    w, h = 1200, 430
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" '
         f'aria-label="O mouse é lido pelo receptor USB 2.4 GHz; teclado e fone pelo Bluetooth do Windows; o controle direto pelo relatório DualShock 4; tudo aparece na barrinha." '
         f'xml:space="preserve" style="white-space:pre">',
         f'<defs><marker id="seta" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto-start-reverse">'
         f'<path d="M0 0L10 5L0 10z" fill="{t["suave"]}"/></marker></defs>',
         f'<rect x=".5" y=".5" width="{w - 1}" height="{h - 1}" rx="24" fill="{t["fundo"]}" stroke="{t["borda"]}"/>']

    def caixa(x, y, bw, bh, titulo, sub, glif=None, cor=None):
        r = [f'<rect x="{x}" y="{y}" width="{bw}" height="{bh}" rx="14" fill="{t["card"]}" stroke="{t["borda"]}"/>']
        tx = x + 20
        if glif:
            r.append(pixels(glif, x + 18, y + (bh - 48) // 2, 3, cor))
            tx = x + 82
        r.append(f'<text x="{tx}" y="{y + bh // 2 - 4}" font-family="{FONTE}" font-size="18" font-weight="700" fill="{t["texto"]}">{titulo}</text>')
        r.append(f'<text x="{tx}" y="{y + bh // 2 + 20}" font-family="{MONO}" font-size="13" fill="{t["suave"]}">{sub}</text>')
        return "".join(r)

    HEADSET = glifo("HeadsetParts")
    GAMEPAD = glifo("GamepadParts")
    linhas = [
        (MOUSE, VERDE, "Mouse Neva", "receptor 3554:F5D5", "Protocolo Compx", "08 04 → % + carregando"),
        (TECLADO, AMARELO, "Teclado K524", 'Bluetooth "BT5.0"', "Windows (Bluetooth)", "nível que o Windows guarda"),
        (HEADSET, VERDE, "Fone PEI-P9008", "Bluetooth", "Windows (Bluetooth)", "Hands-Free / 0x180F"),
        (GAMEPAD, AMARELO, "Controle (DS4)", '"Wireless Controller"', "Relatório DualShock 4", "feature 05 → 0x11 [32]"),
    ]
    alvo_y = 40 + (len(linhas) * 92 - 2) // 2
    for k, (g, cor, n1, s1, n2, s2) in enumerate(linhas):
        y = 30 + k * 96
        s.append(caixa(30, y, 300, 80, n1, s1, g, cor))
        s.append(caixa(430, y, 330, 80, n2, s2))
        s.append(f'<path d="M330 {y + 40} H422" stroke="{t["suave"]}" stroke-width="2" marker-end="url(#seta)"/>')
        s.append(f'<path d="M760 {y + 40} C810 {y + 40} 810 {alvo_y} 852 {alvo_y}" stroke="{t["suave"]}" stroke-width="2" fill="none" marker-end="url(#seta)"/>')
    s.append(caixa(860, alvo_y - 45, 310, 90, "Barrinha ao lado do relógio", "conectou aparece · saiu some"))
    s.append('</svg>')
    return "".join(s)


if __name__ == "__main__":
    for tema, t in TEMAS.items():
        for nome, fn in (("hero", hero), ("cores", cores), ("fluxo", fluxo)):
            (AQUI / f"{nome}-{tema}.svg").write_text(fn(t), encoding="utf-8")
    print("SVGs gerados em", AQUI)
