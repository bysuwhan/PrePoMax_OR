# PrePoMax_OR 유지보수

- Python 실행은 uv를 사용한다.
- 원본은 upstream/master, 포크는 origin/master이다. 동기화할 때 작업 트리를 확인하고 별도 브랜치에서 병합한다. 원본 병합과 포크 구조 변경은 서로 다른 커밋으로 남긴다.
- 공통 코드에는 필요한 호출과 분기만 둔다. 전용 로직은 별도 클래스 또는 기존 형식의 *.Radioss.cs, *.OR.cs 등 partial 파일에 둔다. 파일 전체 재포맷은 피한다.
- WinForms 디자이너 생성 파일의 포크 전용 수정은 피하고 초기화 후 확장한다. 번역은 UiText, UiTranslation 및 ko.txt를 활용한다.
- VTK 탐색 명령은 C#과 C++에서 동일한 번호를 사용한다. 포크 명령은 10001부터 할당하고 중복을 확인한다. PMX 저장 형식에 이 번호 규칙을 적용하지 않는다. 기존 PmxKey와 PmxType을 보존하고 원본에서 새로 추가한 키와 겹치는지 확인한다.
- 병합 후 저장소 루트에서 다음 검사를 수행한다. 솔버 테스트에는 로컬 SHEAR_SIM 예제 및 OpenRadioss 설치가 필요하다. MCP 테스트에는 준비된 Python 런타임과 Debug 설정 파일이 필요하다.

```powershell
dotnet build PrePoMax.sln -p:Platform=x64 -c Debug
pwsh -NoProfile -STA -File scripts/Fork.Smoke.ps1
pwsh -NoProfile -File scripts/OpenRadioss.Smoke.ps1 -Output (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
uv run --no-project scripts/OpenRadioss.Mcp.py
```
