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

## OpenRadioss 벤치마크

활성화된 동적 해석 (OpenRadioss) 스텝이 하나인 모델에서 **도구 → 벤치마크**를 연다. 입력값은 쉼표로 구분한다. 예를 들어 `6, 6×1`은 SMP 6스레드와 MPI 6프로세스를 비교한다. 왼쪽은 프로세스 수, 오른쪽은 프로세스당 스레드 수다. 속도 향상은 첫 조합의 초당 증분 수를 기준으로 계산한다.

MPI는 같은 PC에서 Intel MPI와 `engine_win64_impi.exe`로 실행한다. Intel MPI가 설치되어 있지 않으면 다음 명령으로 앱 전용 런타임을 설치할 수 있다.

```powershell
uv pip install --target "$env:LOCALAPPDATA/PrePoMax_OR/IntelMPI" --no-deps impi-rt==2021.20.0
```

결과는 `%LOCALAPPDATA%\PrePoMax_OR\Benchmark`에 저장한다. 측정 결과에서 SMP나 MPI 행을 선택하고 **적용**을 누르면 **설정 → 솔버 → OpenRadioss**에 병렬 방식과 개수가 저장된다. 기본값은 물리 코어 수만큼의 MPI 프로세스다. 다음 해석과 스텝 예상 시간은 이 설정을 사용한다. 초기 증분으로 계산한 예상 시간은 이후 접촉 및 파손에 따라 달라질 수 있다.

솔버 테스트에 `-Benchmark -Mpi`를 추가하면 SMP, MPI, 하이브리드를 검증한다. `-Benchmark -DefaultCombinations`는 이 PC의 기본 조합을 모두 실행한다.

## OpenRadioss 결과

해석 모니터의 **결과** 버튼은 마지막 프레임을 연다. **결과 → OpenRadioss 결과 열기**에서 A001 같은 원본 파일을 선택하면 같은 폴더에서 같은 작업 이름을 가진 프레임을 번호순으로 읽고 선택한 프레임부터 표시한다. 솔리드 사면체가 들어 있는 FASTMAGI10 애니메이션과 이 포크가 출력한 /TFILE/4 이력을 지원한다.

- Results 탭은 변위 1배와 PLASTIC_STRAIN의 PEEQ를 기본으로 표시한다. 표면 색은 요소 값을 유지하며, 절점 조회는 인접 요소 평균을 사용한다. 소성 변형률 기본 색상 범위는 0~0.5다.
- 강체 부품은 Parts에서 다시 표시할 수 있다. 시간 애니메이션은 파단면을 매 프레임 재구성하며 프레임 사이를 보간하지 않는다.
- 최초 열기에는 A 파일이 필요하다. 프로젝트에 결과를 저장하는 옵션을 켜면 .pmxor에 원본 프레임도 포함하므로 파일 크기가 커질 수 있다.
- T01에 기록된 전체 에너지와 질량 등은 History Outputs에 표시한다. 강체 반력은 /TH/RBODY가 있는 경우에만 제공하며, 시간별 충격량의 차분으로 계산한다.

Debug x64 빌드 후 SHEAR_SIM 예제로 결과 리더와 UI를 검사한다.

```powershell
$frame = (Get-ChildItem ..\SHEAR_SIM\MRS15_pmxor -Recurse -Filter SHEAR_SIMA001 | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
pwsh -NoProfile -STA -File scripts/RadiossAnimation.Smoke.ps1 -First $frame -ReactionFile ..\SHEAR_SIM\mrs15_ori\SHEAR_SIMT01
dotnet run --project scripts/RadiossResults.Smoke -p:Platform=x64 -- $frame "$env:TEMP/or-integrated.png"
```
