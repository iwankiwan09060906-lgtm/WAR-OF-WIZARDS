@echo off
chcp 65001 > nul
rem 배포 전 임베디드 파이썬(python\) 용량 줄이기 — 손 추적기 실행에 필요 없는 것만 지운다 (약 120MB).
rem   pip (설치용) · __pycache__ (실행 때 다시 생김) · 패키지 tests · opencv ffmpeg dll (웹캠은 DirectShow, --video 파일 재생만 MSMF 로 대신)
rem 사용: slim_python.bat [python 폴더]   (기본: 이 폴더의 python\)
cd /d "%~dp0"
set "PYDIR=%~1"
if "%PYDIR%"=="" set "PYDIR=python"
if not exist "%PYDIR%\python.exe" (
  echo [오류] %PYDIR%\python.exe 가 없습니다
  exit /b 1
)
set "SP=%PYDIR%\Lib\site-packages"
for /d %%d in ("%SP%\pip" "%SP%\pip-*.dist-info") do rd /s /q "%%~d"
del /q "%PYDIR%\Scripts\pip*.exe" 2>nul
for /d /r "%PYDIR%" %%d in (__pycache__ tests) do if exist "%%d" rd /s /q "%%d"
del /q "%SP%\cv2\opencv_videoio_ffmpeg*.dll" 2>nul
"%PYDIR%\python.exe" -c "import mediapipe, cv2, PIL, numpy; from mediapipe.tasks.python import vision" || (
  echo [오류] 줄인 뒤 import 실패 - python 폴더를 다시 만드세요 ^(make_embedded_python.bat^)
  exit /b 1
)
echo [완료] %PYDIR% 용량 줄이기 끝
