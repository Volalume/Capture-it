# Windows x64 빌드

PowerShell 7, Git, .NET SDK, Visual Studio의 MSVC x64 및 C++용 CMake 도구와 Windows SDK가 필요합니다. 첫 빌드에서 Git, NuGet, curl.exe, tar.exe로 의존성을 준비합니다.

```powershell
pwsh -NoProfile -File .\publish.ps1
```

배포 파일은 `dist\CaptureIt.exe` 하나입니다. .NET 런타임, 네이티브 브리지, FFmpeg, 글꼴과 라이선스를 포함합니다. NVIDIA 드라이버는 대상 PC에 설치되어 있어야 합니다. GitHub Releases에는 이 EXE를 첨부합니다. 소스 저장소에서는 dist 폴더를 제외합니다.

- 검증 환경은 .NET SDK 11.0.100, 대상 런타임 .NET 10.0.15, MSVC 14.52입니다. 일반 빌드와 배포 빌드의 NuGet 잠금 파일을 각각 관리합니다.
- FFmpeg와 글꼴을 경로로 읽기 위해 전체 추출 방식을 사용합니다. .NET SDK 11에서는 이 호환 모드에 대해 NETSDK1244 경고를 출력합니다. 첫 실행 시 기본적으로 `%TEMP%\.net\CaptureIt`에 파일을 풉니다.
- 개발용 빌드는 `pwsh -File .\build.ps1`로 생성합니다. 배포판 UI 검사는 `dist\CaptureIt.exe --ui-test`, 잘못된 출력에서 녹화를 차단하는 검사는 `dist\CaptureIt.exe --test-unavailable`로 실행합니다. 시험 기록은 실행 위치의 results 폴더에 생성됩니다.
- NVIDIA 공개 SDK에 없는 실험적 읽기 인터페이스를 사용합니다. RTX 4070 SUPER 및 드라이버 621.47의 일반 사용자 환경에서 화면 읽기가 거부되었습니다. 오류 코드 -137이 발생하면 다른 캡처 방식으로 전환하지 않습니다.

[구성 요소 및 출처](THIRD-PARTY.md)
