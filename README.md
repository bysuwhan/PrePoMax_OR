# PrePoMaxShear

이 포크는 [PrePoMax](https://github.com/PrePoMax/PrePoMax) 에서 한국어 지원과 소성 변형 및 파괴 시뮬레이션을 위해 OpenRadioss 솔버 연동을 위한 포크입니다.

[OpenCourant](https://github.com/OpenCourant/OpenCourant) 솔버를 포함시켰습니다.

## 주요 변경점

- 한국어, 중국어, 일본어 인터페이스를 지원합니다.
- 소성 변형 및 파괴 시뮬레이션을 위해 OpenRadioss의 TETRA4/10 + PLAS_TAB + RTCL + TYPE24 + RBODY 구성을 지원하고 OpenCourant 솔버를 내장했습니다.
- ParaView 없이 해석 결과를 확인하고 애니메이션으로 재생할 수 있습니다.
- CPU 코어 수와 병렬 처리 방식(SMP/MPI)별로 벤치마크를 수행하고, 측정 결과를 기반으로 예상 해석 시간을 표시합니다.
- 하나의 해석 결과에 여러 개의 보기를 생성하여 파트 표시 상태와 필드 출력 등을 독립적으로 설정하고 전환할 수 있습니다.
- 모델링을 대체하는 기능을 강화하였습니다.

## 주의사항

20mm 정도 되는 철판의 절단을 쉽게 시뮬레이션 하기 위해 기능들을 추가했으며 전문성을 가지고 엄밀하게 작업한 결과물이 아닙니다. OpenRadioss가 되기는 하지만 모든 옵션들을 구현한 것은 아니라 범용성이 매우 떨어질 걸로 생각합니다.

PrePoMax 의 `.pmx` 파일과 호환성을 보장하지 않으며 `.pmxsh` 확장자로 저장됩니다.

ChatGPT로 작업하였습니다.

프로그램에 오류가 있을 수 있고 이에 대하여 어떤 책임도 지지 않습니다.

## OpenCourant 연동 제한 사항

다음은 PrePoMaxShear에서 OpenCourant로 해석을 실행하고 결과를 열 때 적용되는 제한 사항입니다.

- **해석 단계** — 일반 모델에서 감쇠를 끈 명시적 동적 해석 스텝 하나만 활성화해야 합니다.
- **요소와 단위계** — 1차·2차 사면체 요소만 지원하며, 모든 요소에 솔리드 단면을 지정해야 합니다. 지원 단위계는 `mm-ton-s`, `m-kg-s`, `m-ton-s`입니다.
- **재료** — 온도에 따라 변하지 않는 밀도와 탄성 물성이 필요합니다. 소성 물성은 선택 사항이며, RTCL 파손 모델을 사용하려면 소성 물성과 양수인 `EPScal` 값을 지정해야 합니다.
- 재료 라이브러리에서 `PrePoMaxShear.lib` → `PrePoMaxShear`를 열면 `SHEAR_SIM.pmxsh`의 예제 재질 두 가지를 사용할 수 있습니다. Python과 MCP에서는 `pmx.model.materials.add_shear('MildSteel_RTCL')` 또는 `pmx.model.materials.add_shear('HardenSteel')`로 모델에 복사합니다.
- **경계조건과 하중** — 전역 좌표계의 고정 및 변위·회전 경계조건만 지원합니다. 회전은 강체 참조점에만 지정할 수 있으며, 0이 아닌 변위나 회전에는 표 형식의 진폭이 필요합니다. 하중, 사전 정의 필드, 초기 조건은 비활성화해야 합니다.
- **구속과 접촉** — 구속 조건은 강체만 지원합니다. 면 대 면 접촉은 `TYPE24`로 변환하며, 접촉 강성은 자동으로 계산하고 표면 상호작용 설정에서는 마찰계수만 반영합니다. 접촉면 자동 조정과 작은 미끄럼 옵션은 꺼야 합니다.
- **결과 출력** — 스텝의 이력 출력은 비활성화하고 강체 반력은 OpenRadioss 해석 설정에서 지정합니다. 애니메이션 출력에는 CalculiX 필드 출력 설정이 적용되지 않습니다. 내장 결과 뷰어는 사면체 솔리드 애니메이션(`A001` 등)과 이 포크에서 생성한 이력 파일(`T01`)을 지원합니다.
---

## English

This fork of [PrePoMax](https://github.com/PrePoMax/PrePoMax) adds Korean language support and integrates OpenRadioss for simulations of plastic deformation and fracture.

It includes the [OpenCourant](https://github.com/OpenCourant/OpenCourant) solver.

### Key changes

- The user interface is available in Korean, Chinese, and Japanese.
- PrePoMaxShear includes the OpenCourant solver and supports the OpenRadioss configuration `TETRA4/10 + PLAS_TAB + RTCL + TYPE24 + RBODY` for simulating plastic deformation and fracture.
- You can view and animate simulation results without ParaView.
- The program benchmarks different CPU core counts and parallel processing modes (SMP and MPI) and uses the measurements to estimate simulation time.
- You can create multiple views of the same results and switch between them. Each view has its own settings for part visibility, field output, and other display options.
- Features that replace manual modeling steps have been improved.

### Important notes

I added these features to make it easier to simulate cutting steel plates about 20 mm thick. I developed them without specialist expertise or a rigorous engineering process. OpenRadioss works, but only a subset of its options is implemented, so I expect this fork to have limited use for general-purpose simulations.

Compatibility with PrePoMax’s `.pmx` files is not guaranteed. Projects are saved with the `.pmxsh` extension. To open an existing `.pmxor` file, rename its extension to `.pmxsh`.

I used ChatGPT to develop this fork.

The program may contain errors. I accept no responsibility for them.

### OpenCourant integration limitations

The following limitations apply when you run simulations with OpenCourant and open the results in PrePoMaxShear.

- **Analysis steps** — Use a general model with exactly one active explicit dynamic step. Disable damping for that step.
- **Elements and units** — Only linear and quadratic tetrahedral elements are supported. Assign a solid section to every element. The supported unit systems are `mm-ton-s`, `m-kg-s`, and `m-ton-s`.
- **Materials** — Density and elastic properties are required and must be independent of temperature. Plastic properties are optional unless you use the RTCL failure model, which requires both plastic properties and a positive `EPScal` value.
- Open `PrePoMaxShear.lib` → `PrePoMaxShear` in the material library for the two sample materials from `SHEAR_SIM.pmxsh`. Python and MCP can copy them into the model with `pmx.model.materials.add_shear('MildSteel_RTCL')` or `pmx.model.materials.add_shear('HardenSteel')`.
- **Boundary conditions and loads** — Only fixed and displacement/rotation boundary conditions in the global coordinate system are supported. You can prescribe rotations only at rigid body reference points. Any nonzero displacement or rotation requires a tabular amplitude. Disable all loads, predefined fields, and initial conditions.
- **Constraints and contact** — Only rigid body constraints are supported. The program converts surface-to-surface contact to `TYPE24`, calculates contact stiffness automatically, and uses only the friction coefficient from the surface interaction settings. Disable automatic contact surface adjustment and small sliding.
- **Output** — Disable history output for the step and configure rigid body reaction forces in the OpenRadioss analysis settings. CalculiX field output settings do not affect animation output. The built-in results viewer supports animation files for tetrahedral solids (such as `A001`) and history files (`T01`) generated by this fork.
