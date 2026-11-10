# 프로그램 아이콘 생성 스크립트 (QR 모양 + 화살표)
# 실행: python tools/make_icon.py  → assets/icon.ico, assets/icon.png 생성
from PIL import Image, ImageDraw
import os

BLUE = (30, 99, 214, 255)      # 포인트 색 (#1E63D6)
WHITE = (255, 255, 255, 255)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "assets")
os.makedirs(ASSETS, exist_ok=True)


def finder(draw, x, y, u):
    """QR 코드의 모서리 사각형(파인더 패턴) 하나를 그린다. u = 한 칸 크기"""
    draw.rectangle([x, y, x + 7 * u, y + 7 * u], fill=WHITE)
    draw.rectangle([x + u, y + u, x + 6 * u, y + 6 * u], fill=BLUE)
    draw.rectangle([x + 2 * u, y + 2 * u, x + 5 * u, y + 5 * u], fill=WHITE)


def render(size):
    S = 32  # 기준 격자: 32칸
    scale = 8
    big = size * scale
    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    u = big / S
    r = big * 0.2
    d.rounded_rectangle([0, 0, big - 1, big - 1], radius=r, fill=BLUE)

    m = 4.5 * u   # 여백
    fu = u * 1.55  # 파인더 한 칸 크기 (7칸 = 10.85칸 분량)
    fw = 7 * fu
    finder(d, m, m, fu)                 # 좌상
    finder(d, big - m - fw, m, fu)      # 우상
    finder(d, m, big - m - fw, fu)      # 좌하

    # 우하단: 화살표 (→ 느낌의 굵은 화살표)
    ax0 = big - m - fw
    ay0 = big - m - fw
    aw = fw
    cx = ax0 + aw * 0.5
    cy = ay0 + aw * 0.5
    t = aw * 0.16  # 선 굵기
    # 가로 막대
    d.rounded_rectangle([ax0 + aw * 0.08, cy - t / 2, ax0 + aw * 0.72, cy + t / 2],
                        radius=t / 2, fill=WHITE)
    # 화살촉 (삼각형)
    d.polygon([(ax0 + aw * 0.55, ay0 + aw * 0.18),
               (ax0 + aw * 0.96, cy),
               (ax0 + aw * 0.55, ay0 + aw * 0.82)], fill=WHITE)

    return img.resize((size, size), Image.LANCZOS)


sizes = [256, 128, 64, 48, 40, 32, 24, 20, 16]
images = [render(s) for s in sizes]
images[0].save(os.path.join(ASSETS, "icon.png"))
images[0].save(os.path.join(ASSETS, "icon.ico"), format="ICO",
               sizes=[(s, s) for s in sizes], append_images=images[1:])
print("아이콘 생성 완료:", os.path.join(ASSETS, "icon.ico"))
