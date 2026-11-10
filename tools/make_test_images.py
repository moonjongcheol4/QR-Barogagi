# 테스트용 QR 이미지 생성 스크립트
# 실행: python tools/make_test_images.py  → test-images/ 폴더에 생성
import os
import qrcode
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "test-images")
os.makedirs(OUT, exist_ok=True)


def make_qr(data, box=10, border=4):
    q = qrcode.QRCode(error_correction=qrcode.constants.ERROR_CORRECT_M,
                      box_size=box, border=border)
    q.add_data(data)
    q.make(fit=True)
    return q.make_image(fill_color="black", back_color="white").convert("RGB")


cases = {
    # 파일명: 내용
    "01_https_link.png": "https://www.moe.go.kr/main.do?s=moe",
    "02_short_url.png": "https://bit.ly/3abcDEF",
    "03_plain_text.png": "안녕하세요. 이것은 일반 글자입니다. 링크가 아닙니다.",
    "04_wifi.png": "WIFI:T:WPA;S:School-Guest;P:password1234;;",
    "05_contact_vcard.png": "BEGIN:VCARD\nVERSION:3.0\nN:홍;길동\nFN:홍길동\nTEL:010-1234-5678\nEND:VCARD",
    "06_korean_path.png": "https://ko.wikipedia.org/wiki/큐싱",
    "07_http_only.png": "http://example.com/notice",
    "08_at_sign_trick.png": "https://www.naver.com@evil-site.example/login",
    "09_ip_address.png": "http://192.168.0.10:8080/admin",
}

for name, data in cases.items():
    make_qr(data).save(os.path.join(OUT, name))

# 10. 한 장에 QR 두 개
a = make_qr("https://www.youtube.com/watch?v=dQw4w9WgXcQ", box=8)
b = make_qr("https://www.google.com/maps", box=8)
w = a.width + b.width + 120
h = max(a.height, b.height) + 80
canvas = Image.new("RGB", (w, h), "white")
canvas.paste(a, (40, 40))
canvas.paste(b, (a.width + 80, 40))
canvas.save(os.path.join(OUT, "10_two_qr_in_one.png"))

# 11. 작고 흐린 QR (실제 캡처가 흐릿한 상황 재현)
small = make_qr("https://www.kice.re.kr/", box=3, border=2)
small = small.resize((90, 90), Image.BILINEAR).filter(ImageFilter.GaussianBlur(0.8))
bg = Image.new("RGB", (400, 300), (245, 245, 245))
bg.paste(small, (150, 100))
bg.save(os.path.join(OUT, "11_small_blurry.png"))

# 12. 색 반전 QR (어두운 배경에 밝은 코드)
inv = make_qr("https://www.ebs.co.kr/")
from PIL import ImageOps
ImageOps.invert(inv).save(os.path.join(OUT, "12_inverted.png"))

# 13. 화면 캡처처럼 생긴 이미지 (문서 안에 QR이 들어간 상황)
doc = Image.new("RGB", (1000, 700), "white")
d = ImageDraw.Draw(doc)
try:
    font = ImageFont.truetype("malgun.ttf", 28)
except Exception:
    font = ImageFont.load_default()
d.text((60, 50), "가정통신문 - 학부모 설문 참여 안내", fill="black", font=font)
d.text((60, 110), "아래 QR 코드를 스캔하여 설문에 참여해 주세요.", fill=(60, 60, 60), font=font)
qr = make_qr("https://forms.gle/exampleSurvey123", box=6)
doc.paste(qr, (60, 180))
doc.save(os.path.join(OUT, "13_document_screenshot.png"))

# 14. QR이 없는 그림 (실패 안내 테스트)
no = Image.new("RGB", (400, 300), (230, 240, 255))
d = ImageDraw.Draw(no)
d.ellipse([100, 60, 300, 240], fill=(30, 99, 214))
no.save(os.path.join(OUT, "14_no_qr.png"))

# 15. JPG 저장 (압축 노이즈)
make_qr("https://www.kosac.re.kr/").save(os.path.join(OUT, "15_jpeg.jpg"), quality=60)

print("테스트 이미지 생성 완료:", OUT)
for f in sorted(os.listdir(OUT)):
    print(" -", f)
