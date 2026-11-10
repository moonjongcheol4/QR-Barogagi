# GitHub에 올리기 — 선생님이 직접 하실 일 (약 15분)

> 아래 순서대로 하시면 됩니다. 명령어는 PowerShell 창에 붙여넣으면 됩니다.
> (시작 메뉴 → "PowerShell" 검색 → 실행. 관리자 권한은 필요 없습니다.)

## 1단계. GitHub에서 빈 저장소 만들기 (웹)

1. 브라우저에서 https://github.com/new 에 들어갑니다. (구글 계정으로 로그인되어 있어야 합니다)
2. 다음처럼 입력합니다.
   - **Repository name**: `QR-Barogagi`
   - **Description**: `컴퓨터에 있는 QR 코드를 스마트폰 없이 바로 여는 Windows 프로그램`
   - **Public** 선택 (누구나 내려받을 수 있게)
   - **Add a README file**, **.gitignore**, **license** 는 모두 **체크하지 않습니다.** (이미 만들어 두었습니다)
3. 초록색 **Create repository** 버튼을 누릅니다.
4. 만들어진 페이지는 그대로 두고 2단계로 갑니다.

## 2단계. 내 컴퓨터의 파일을 GitHub로 올리기 (PowerShell)

PowerShell을 열고 아래 세 줄을 **한 줄씩** 붙여넣어 실행합니다.

```powershell
cd D:\QR-Barogagi
```

```powershell
git remote add origin https://github.com/moonjongcheol4/QR-Barogagi.git
```

```powershell
git push -u origin main
```

- 마지막 명령을 실행하면 **"GitHub에 로그인"** 창(브라우저)이 뜹니다.
  **Sign in with your browser** → 브라우저에서 **Authorize** 를 누르면 됩니다.
- 끝나면 PowerShell에 `main -> main` 같은 글자가 보입니다.
- 브라우저에서 https://github.com/moonjongcheol4/QR-Barogagi 를 새로고침하면 README와 코드가 보입니다.

## 3단계. 실행 파일(exe)을 Releases에 올리기 (웹)

1. 저장소 페이지 오른쪽의 **Releases** → **Create a new release** 를 누릅니다.
   (또는 https://github.com/moonjongcheol4/QR-Barogagi/releases/new)
2. **Choose a tag** 를 누르고 `v1.0.0` 을 입력한 뒤 **Create new tag: v1.0.0** 을 선택합니다.
3. **Release title**: `QR 바로 가기 1.0.0`
4. 설명 칸에는 `docs\RELEASE-NOTES-1.0.0.md` 파일의 내용을 복사해 붙여넣습니다.
5. 아래 **Attach binaries by dropping them here or selecting them** 영역에
   `D:\QR-Barogagi\dist\QR-Barogagi.exe` 파일을 **끌어다 놓습니다.**
6. 초록색 **Publish release** 를 누릅니다.

이제 README의 **"최신 버전 다운로드"** 링크가 동작합니다. 이 주소를 동료 선생님들께 알려 주시면 됩니다.

👉 https://github.com/moonjongcheol4/QR-Barogagi/releases/latest

## 4단계. (선택) 저장소 소개 정리

저장소 페이지 오른쪽 위 **About** 옆 톱니바퀴 ⚙ 를 눌러
- **Topics** 에 `qr-code`, `windows`, `korean`, `education` 을 넣으면 검색에 잘 걸립니다.

---

## 나중에 프로그램을 고쳐서 새 버전을 올릴 때

```powershell
cd D:\QR-Barogagi
.\build.ps1
git add -A
git commit -m "무엇을 고쳤는지 한 줄"
git push
```

그 다음 3단계를 반복하되, 태그를 `v1.0.1`, `v1.1.0` 처럼 올려서 새 Release를 만들고 새 exe를 올립니다.
