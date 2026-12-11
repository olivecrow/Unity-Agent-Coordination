# 변경 기록

[English](CHANGELOG.md) | [한국어](CHANGELOG.ko.md)

## 0.9.0 - 2026-12-12

- `Window > AI Agent Coordination` 창에 설치된 패키지 버전을 표시하고 GitHub Releases에서 최신 안정 버전을 비동기 확인해, 업데이트가 있을 때만 버전 옆에 영문 안내(`Update available (vX.Y.Z)`)와 **Update** 버튼을 표시합니다. SemVer 및 GitHub 릴리즈 파싱 단위 테스트(`PackageUpdateCheckerTests`)를 추가했습니다.
- `package.json`, 동봉 스킬, 프로토콜 문서, README에 저장소 Git URL을 추가하고, 에이전트가 대화당 1회 비차단 방식으로 새 버전을 확인해 사용자에게 업데이트 의향을 묻도록 지침을 추가했습니다.
- 워처·폴링 대기 중 모두 유휴 시간을 낭비하지 말고 독립 작업을 진행하도록 대기 지침을 강화하고, 번호표 작업 내용(`label`)을 사용자와 대화 중인 언어로 작성하도록 지침과 MCP 파라미터 설명을 보강했습니다.

## 0.8.0 - 2026-12-10

- 새 프로젝트 검증 진입점(`manage_unity_project_tickets`, `ExecuteProjectJson`)으로 전환해 여러 Unity Editor가 열려 있을 때도 모든 번호표 명령이 `project_path`를 검증하고 불일치 시 `project_mismatch`로 즉시 실패하도록 합니다. 모든 공개 큐 변경 경로가 `project_path`를 필수로 요구하며, v0.7.1 이하의 레거시 미검증 진입점(`manage_unity_agent_coordination`, `ExecuteJson`)으로 폴백하지 않습니다.
- Windows 프로젝트 경로의 별칭과 유니코드 공백 처리를 수정했습니다. 중단된 스킬 갱신을 재시도하고, 손상된 큐를 수동 초기화할 때 원본을 보관하며, 긴 프로젝트 경로에서 차례 알림을 전달합니다.
- 동봉 에이전트 스킬과 프로토콜 레퍼런스를 선형 실행 절차, 범용 브리지 및 환경 도구 기반 대상 지정, 전체 `error_code` 대응표·JSON 스키마, 단순화된 전체 저장 지침(`File > Save` 및 열린 창 저장) 중심으로 재구성하고, `wait_for_turn.ps1`이 `Renamed`와 `Created` 이벤트를 모두 감지하도록 보강했습니다.

## 0.7.1 - 2026-12-04

- Unity Pipeline을 사용하는 Unity CLI나 Coplay MCP 등 대상 Unity Editor에 연결할 수 있는 브리지를 확인하도록 안내합니다. 한 경로가 실패하면 다른 구성된 경로를 시도하고, 번호표 명령의 결과가 불명확하면 현재 상태를 확인한 뒤 재시도합니다.

## 0.7.0 - 2026-11-27

- Editor 창의 각 번호표에 **Cancel Ticket**을 추가합니다. 선택한 번호표를 취소해도 나머지 대기열을 유지하고 다음 차례에 알림을 보냅니다. 사용 중인 번호표를 취소할 때는 해당 세션이 Editor 사용을 끝냈는지 확인합니다.
- 에이전트는 번호표를 발급받기 전에 프로그램, 모델, 추론 수준, 대화 제목을 조회해 보내고 점유 전에 기록된 값을 확인해야 합니다. 조회 후에도 확인할 수 없는 값만 `Unknown`으로 적습니다. API는 기존 클라이언트를 위해 필드 누락을 계속 허용합니다.

## 0.6.1 - 2026-11-19

- 에디터 작업 전후에 Unity에서 Ctrl+S로 저장하고 Shader Graph 같은 창의 미저장 변경사항도 저장하도록 동봉 스킬을 갱신합니다.

## 0.6.0 - 2026-11-16

- 대기 에이전트가 Unity 상태를 반복 조회하지 않고 차례 신호를 받을 수 있도록 선택형 로컬 파일 알림과 PowerShell 7 수신기를 추가합니다. 알림 후에도 상태 확인과 점유가 필요합니다.
- 기존 클라이언트와 FIFO 동작을 유지합니다. 알림 실패·시간 초과 시 상태 확인을 사용하며, 이미 종료된 대화는 알림으로 다시 시작되지 않습니다.
- 기존의 수정되지 않은 프로젝트 스킬에 수신기를 추가하고 사용자 파일을 보존합니다.

## 0.5.2 - 2026-11-15

- 번호표에 에이전트 프로그램, 모델, 추론 수준, 대화 이름을 기록하고 표시합니다. 확인할 수 없는 값은 명시하며 기존 클라이언트 및 대기열과 호환됩니다.
- Editor 도메인 재로드 후 패키지를 사용할 수 있게 된 다음 프로젝트 로컬 스킬을 설치합니다.

## 0.5.1 - 2026-11-11

- 번호표 보유를 활성 대화 한 턴으로 한정합니다. 같은 대화에서 계속 작업할 예정이어도 최종 응답이나 사용자 입력 대기 전에 사용 중인 번호표는 반납하고 대기 중인 번호표는 취소합니다.
- 정리 결과 확인, 미해결 상태 보고, 재개 시 새 FIFO 번호표 발급을 명시합니다. 동봉 스킬·기본 프롬프트·한영 문서·MCP 도구 설명을 일치시키며, 턴 종료는 자동 감지하지 않습니다.

## 0.5.0 - 2026-10-19

- 이전 조정 시스템을 프로젝트별 FIFO 번호표 하나로 교체했습니다. 명령은 enqueue·status·acquire·release·cancel뿐입니다.
- 작업 등록·리비전 입력·저장소/worktree 식별·경로 claim·역할·Editor owner handoff와 별도 컴파일/테스트/커밋 검증 실행기를 제거했습니다.
- 필수 Newtonsoft JSON·Unity Test Framework 의존성을 제거하고 Unity와 기본 .NET API만 사용합니다. Coplay는 선택형 연결 어댑터입니다.
- domain reload 중에도 점유를 보존하고 프로세스 간 잠금 안에서 번호 순서를 정합니다. 번호표는 자동 만료하지 않습니다.
- 버전 관리가 없는 JSON 전체 생명주기, 소유권, 취소, 동시 요청, 상태 복원, 프로젝트 격리를 회귀 테스트합니다.
- 호환성 변경: 이전 명령 schema와 조정 상태는 가져오지 않습니다. 업그레이드 전에 이전 세션을 종료해야 합니다.

## 0.4.0 - 2026-10-18

- Unity 패키지 import 후 Codex 스킬을 해당 프로젝트의 `.agents/skills/unity-agent-coordination`에 자동 등록합니다.
- 관리 파일 해시를 기록해 수정되지 않은 파일만 갱신하며, 정상 Package Manager 제거 시 패키지 소유 파일만 정리합니다. 사용자 수정과 비관리 스킬은 경고와 함께 보존합니다.
- 스킬을 해당 프로젝트와 이미 설치된 패키지에 한정하고, 전역 스킬 설치와 자동 패키지 bootstrap을 제거했습니다.
- 설치·반복 등록·업데이트·제거·사용자 수정 보존을 확인하는 파일시스템 회귀 테스트를 추가했습니다.
- Unity 참조 어셈블리 컴파일과 격리 테스트를 실제 Editor callback·Unity Test Runner 검증과 구분해 문서화했습니다.

## 0.3.0 - 2026-08-29

- import, 컴파일, Console 확인, 테스트, Play Mode, 빌드, 직렬화 편집과 사용자 정의 작업을 commit 없이 요청할 수 있는 Editor 점유 대기열을 추가했습니다.
- 하나의 논리적 agent와 같은 HEAD에서도 독립 작업 세션을 여러 개 등록할 수 있도록 `session_id`를 추가했습니다. 생략하면 하위 호환을 위해 `agent_id`를 세션 ID로 사용합니다.
- FIFO Editor 점유 lease, 선택형 요청 멱등성 키, heartbeat 만료, 취소와 exact-SHA 검증 간 상호 배제를 추가했습니다.
- 경로를 명시한 Editor 점유 요청은 해당 세션의 기존 claim 범위 안에서만 허용하고 Console 확인처럼 경로와 무관한 작업은 scope 없이 요청할 수 있게 했습니다.
- 저장된 coordination 상태를 schema version 2로 마이그레이션하고 상태 창과 전송 중립 API에 Editor 점유 세션과 요청을 표시합니다.
- 공개 명령 라우터 signature를 사용하는 테스트가 컴파일되도록 Editor 테스트 어셈블리에 NUnit과 Newtonsoft JSON precompiled reference를 명시했습니다.
- `com.unity.nuget.newtonsoft-json`을 패키지와 함께 자동 resolve되는 필수 UPM 의존성으로 확인했습니다.
- Codex 스킬이 기존 패키지 소스와 버전을 유지하고 패키지가 없을 때만 태그가 지정된 Git 의존성을 추가하도록 했습니다.
- 패키지 설치가 프로젝트의 Unity MCP provider를 설치하거나 교체하지 않는다는 점을 문서화했습니다.

## 0.2.0 - 2026-08-28

- 패키지와 어셈블리를 `Olivecrow.UnityAgentCoordination` namespace로 변경했습니다.
- 공개 전송 중립 C#/JSON 명령 라우터를 추가했습니다.
- Coplay Unity MCP를 필수 패키지 의존성에서 제거했습니다.
- Coplay 등록을 HTTP와 stdio를 지원하는 version-defined 선택형 어댑터로 분리했습니다.
- 패키지 UI와 기본 문서를 영어로 전환하고 별도 한국어 문서를 추가했습니다.
- package manifest의 최소 Unity 버전을 제거하고 Unity `6000.3.22f1`을 테스트 버전으로만 기록했습니다.
- 기본 상태 루트를 `%LOCALAPPDATA%/Olivecrow/UnityAgentCoordination`으로 변경했습니다.

## 0.1.1

- 작업 성격, 단계, 요약, 시작 시각과 heartbeat 시각을 구조화했습니다.
- Editor 창에 실시간 작업 및 검증 대기열 표시를 추가했습니다.
- stale agent의 claim과 대기 검증 정리를 추가했습니다.
- Unity 프로젝트에서는 기존 canonical Editor 하나만 사용하고 추가 worktree를 기본 생성하지 않도록 운영 규칙을 명확히 했습니다.

## 0.1.0

- Git worktree 사이에서 공유하는 저장소 경로 claim과 agent heartbeat를 추가했습니다.
- 컴파일과 EditMode/PlayMode 테스트를 위한 직렬 검증 대기열을 추가했습니다.
- exact-SHA 검증, owner handoff, 원자적 정리와 stale owner 복구를 추가했습니다.
- 첫 MCP 어댑터와 에이전트 운영 지침을 추가했습니다.
