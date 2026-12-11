# Editor 번호표 프로토콜

각 명령은 대상 Unity Editor 안에서 실행하며, 그 프로젝트 폴더의 FIFO 대기열에 동작합니다. 별도 작업 등록·리비전·역할·파일 범위·VCS 메타데이터·외부 실행 파일은 필요하지 않습니다.

## 핵심 보유 기간 및 안전 규칙

- **활성 대화 한 턴 전용:** 번호표는 현재 활성 대화 턴 안에서만 보유합니다. 현재 Editor 작업이 끝나면 즉시 반납하고, 최종 응답으로 턴을 끝내거나 사용자의 응답·확인·승인을 기다리려고 작업을 멈추기 전에는 반드시 정리합니다. 전체 작업이 같은 대화에서 계속될 예정이어도 같습니다. 현재 작업을 계속하는 동안의 진행 메시지와 도구 실행 대기는 턴 종료가 아닙니다.
- **`session_id`와 번호표 수명:** 충돌하지 않는 고유한 `session_id`(예: 호스트 세션/대화 ID 또는 UUID — `task-a` 같은 공용 상수 금지)를 생성합니다. `session_id`는 여러 턴에서 유지할 수 있지만 번호표는 유지할 수 없습니다. 이전 턴에서 남긴 자기 번호표가 있다면 먼저 정리와 제거 확인을 마친 뒤 새 번호표를 발급받습니다.
- **대기 시간 활용:** 자기 차례를 기다리는 동안(알림 수신기 사용 또는 `status` 폴링 모두) 시간을 낭비하며 멈춰 있지 말고, 파일 읽기·코드/에셋 분석·정확한 수정 계획 수립·Unity에 영향을 주지 않는 작업 등 독립적으로 할 수 있는 일을 진행해 점유 직후 Editor 작업을 빠르게 마치고 반납할 수 있게 준비합니다. 단, `acquire` 성공 전에는 라이브 Editor를 사용·유발하거나 열린 Unity 프로젝트에 import를 일으키는 파일을 쓰지 마세요.
- **정리 및 제거 검증:** 사용자에게 제어를 넘기기 전에 자신이 시작한 Editor 작업을 완료하거나 안전하게 중단하고, 사용 중인 번호표를 보유한 상태에서 주어진 환경에서 사용 가능하며 가장 간단한 방법으로 Editor 전체 저장(`File > Save` 및 Shader Graph 등 자체 저장 명령이 있는 열린 창 저장; Play Mode에서는 씬 저장 생략)을 실행한 뒤, `active` 번호표는 `release`, `waiting` 번호표는 `cancel`합니다(대기 번호표를 반납하려고 먼저 `acquire`하지 않습니다). 응답의 `success: true`, 일치하는 `project_path`, `queue.tickets`에서 자기 `ticket_id` 제거 여부를 확인합니다. 응답이 누락되거나 불명확하면 `status`로 재확인한 뒤 정리를 재시도하고, 끝내 확인이 불가능하면 Editor 사용을 중단한 채 `session_id`, `ticket_id`, 오류를 보고하며 반납 완료로 단정하지 않습니다.
- **자동 턴 감지 및 만료 없음:** 패키지는 대화 턴 종료나 사용자 입력 대기를 감지할 수 없으며 번호표는 자동 만료하지 않습니다. 한 세션은 미반납 번호표를 최대 하나만 보유할 수 있고, `enqueue` 재시도는 원래 메타데이터와 `notification_token`이 담긴 기존 번호표를 그대로 반환합니다. 활성 번호표는 최대 하나이며, 번호(`number`)는 프로세스 간 뮤텍스 안에서 발급되므로 시각이 같아도 FIFO 순서를 보장합니다.

## 명령

모든 명령에 대상 Unity 프로젝트 폴더의 절대 경로인 `project_path`를 전달해야 합니다. 라우터는 `project_path`를 정규화(Windows 슬래시·대소문자·8.3 별칭·심볼릭 링크 포함)하고, 대기열을 변경하기 전에 경로 불일치(`project_mismatch`)나 상대/잘못된 경로(`invalid_project_path`)를 즉시 거절합니다.

| 명령 | API 필수 입력 | 추가 입력 | 동작 |
| --- | --- | --- | --- |
| `status` | `project_path` | — | 정규화된 `project_path`와 현재 `queue` 스냅샷 반환 |
| `enqueue` | `project_path`, `session_id` | **에이전트 필수:** `program`, `model`, `reasoning_effort`, `session_name`<br>**권장:** `label` (사용자와 대화 중인 언어로 작성)<br>**선택:** `notification_token` (32자리 16진수) | 새 `waiting` 번호표 발급(또는 해당 세션의 기존 미반납 번호표를 변경 없이 반환) |
| `acquire` | `project_path`, `session_id`, `ticket_id` | — | `queue.next_ticket_id == ticket_id`이고 Editor가 준비 상태일 때 `active`로 전환 |
| `release` | `project_path`, `session_id`, `ticket_id` | — | 자신의 `active` 번호표 제거(`ticket.state: "released"`) 후 다음 번호표에 알림 |
| `cancel` | `project_path`, `session_id`, `ticket_id` | — | 자신의 `waiting` 또는 `active` 번호표 제거(`ticket.state: "canceled"`) 후 다음 번호표에 알림 |

### `enqueue` 시 세션 메타데이터

매 `enqueue` 호출 전에 현재 런타임/세션 컨텍스트와 호스트가 공식 제공하는 메타데이터 조회 도구·스킬을 확인해(임의의 로컬 사용자 프로필 파일 탐색 금지) `program`, `model`, `reasoning_effort`, `session_name`을 검증합니다. 네 필드를 모두 전송하며, 확인 후에도 알 수 없는 값만 문자열 `Unknown`으로 적습니다. `acquire` 전에 응답 `ticket`의 네 값이 제출한 값과 일치하는지 검증합니다. 짧은 작업 설명인 `label`은 사용자와 대화하고 있는 언어로 작성합니다. 기존 클라이언트 호환성을 위해 API는 누락을 허용하며 Editor 창에는 `Unknown`으로 표시됩니다.

## JSON 요청 및 응답 예시

### 요청

```json
{"action":"status","project_path":"/abs/path/to/unity-project"}
```

```json
{
  "action": "enqueue",
  "project_path": "/abs/path/to/unity-project",
  "session_id": "session-7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "label": "로비 씬 검사",
  "program": "Example Agent",
  "model": "Example Model",
  "reasoning_effort": "high",
  "session_name": "로비 씬 검토",
  "notification_token": "0123456789abcdef0123456789abcdef"
}
```

```json
{"action":"acquire","project_path":"/abs/path/to/unity-project","session_id":"session-7c9e6679-7425-40de-944b-e07fc1f90ae7","ticket_id":"<반환된 ID>"}
```

```json
{"action":"release","project_path":"/abs/path/to/unity-project","session_id":"session-7c9e6679-7425-40de-944b-e07fc1f90ae7","ticket_id":"<반환된 ID>"}
```

```json
{"action":"cancel","project_path":"/abs/path/to/unity-project","session_id":"session-7c9e6679-7425-40de-944b-e07fc1f90ae7","ticket_id":"<반환된 ID>"}
```

### 성공 응답 형태

```json
{
  "success": true,
  "message": "OK",
  "project_path": "/abs/path/to/unity-project",
  "ticket": {
    "ticket_id": "3f9a1b2c4d5e6f708192a3b4c5d6e7f8",
    "number": 1,
    "session_id": "session-7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "label": "로비 씬 검사",
    "program": "Example Agent",
    "model": "Example Model",
    "reasoning_effort": "high",
    "session_name": "로비 씬 검토",
    "notification_token": "0123456789abcdef0123456789abcdef",
    "state": "waiting",
    "issued_utc": "/Date(1760832000000)/"
  },
  "queue": {
    "tickets": [
      {
        "ticket_id": "3f9a1b2c4d5e6f708192a3b4c5d6e7f8",
        "number": 1,
        "session_id": "session-7c9e6679-7425-40de-944b-e07fc1f90ae7",
        "label": "로비 씬 검사",
        "program": "Example Agent",
        "model": "Example Model",
        "reasoning_effort": "high",
        "session_name": "로비 씬 검토",
        "notification_token": "0123456789abcdef0123456789abcdef",
        "state": "waiting",
        "issued_utc": "/Date(1760832000000)/"
      }
    ],
    "next_ticket_id": "3f9a1b2c4d5e6f708192a3b4c5d6e7f8"
  }
}
```

### 오류 응답 형태

```json
{
  "success": false,
  "error_code": "project_mismatch",
  "message": "Target project mismatch: requested '/abs/path/to/project-a', but this Editor is '/abs/path/to/project-b'.",
  "project_path": "/abs/path/to/project-b"
}
```

### 생략 필드 규칙 (`EmitDefaultValue = false`)

- 성공과 실패를 포함한 모든 응답에는 응답한 Editor의 정규화된 `project_path`가 포함됩니다.
- **오류 응답**(`success: false`)에서는 `queue`와 `ticket`이 생략되고 `error_code`가 포함됩니다.
- **`status`** 응답에서는 `ticket`이 생략됩니다.
- 활성 번호표가 없으면 `queue.active_ticket_id`가 생략됩니다.
- 활성 번호표가 있거나 대기열이 비어 있으면 `queue.next_ticket_id`가 생략됩니다.
- 알림 토큰을 등록하지 않았으면 `ticket.notification_token`이 생략됩니다.
- `release`와 `cancel` 성공 시 `ticket.state`는 `"released"` 또는 `"canceled"`이며 해당 번호표는 이미 `queue.tickets`에서 제거되어 있습니다.

## 오류 코드와 에이전트 조치

| `error_code` | 의미 | 에이전트 필수 조치 |
| --- | --- | --- |
| `project_mismatch` | 다른 열린 Unity Editor가 응답함(대기열 미변경) | 응답의 `project_path`를 확인하고 의도한 Editor로 대상을 재지정(예: Unity CLI `--project-path`, 다른 MCP/브리지, 환경·창 조회 도구 활용) |
| `invalid_project_path` | `project_path`가 상대 경로·공백이거나 현재 OS에서 잘못된 경로 | 대상 Unity 프로젝트 폴더의 유효한 절대 경로 전달 |
| `missing_parameter` | 필수 `action`, `project_path`, `session_id`, 또는 `ticket_id` 누락 | 요청 파라미터를 보완해 재시도 |
| `parameters_required` / `invalid_json` / `unknown_action` | 잘못된 JSON 형식 또는 허용되지 않은 `action` | JSON 직렬화를 수정하고 `status`, `enqueue`, `acquire`, `release`, `cancel` 중 하나 사용 |
| `not_your_turn` | 앞선 번호표가 FIFO 순서상 대기 중(내 순번 유지됨) | 현재 턴에서 계속 대기, 사용자에게 제어를 넘기기 전에는 `cancel` |
| `editor_busy` | 다른 번호표가 `active`이거나 Editor가 컴파일·import·빌드·Play Mode 전환 중(내 순번 유지됨) | 현재 턴에서 대기하며 `status`상 내 차례 및 준비 상태 확인 후 재시도, 제어를 넘기기 전에는 `cancel` |
| `ticket_not_active` | `waiting` 상태 번호표에 `release` 호출 | `release` 대신 `cancel` 호출 |
| `ticket_not_found` | 번호표가 대기열에 없음(이미 정리되었거나 사용자가 Editor 창에서 취소) | `status`로 재확인하고, 내 `active` 번호표가 외부에서 사라졌다면 즉시 Editor 작업 중단 |
| `not_ticket_owner` | `session_id`가 번호표 소유자와 불일치 | 다른 세션의 번호표는 절대 조작하지 말고 `status`로 자신의 `session_id`/`ticket_id` 확인 |
| `invalid_notification` | `notification_token`이 32자리 16진수가 아님 | `wait_for_turn.ps1`로 다시 발급받거나 생략하고 `status` 폴링 사용 |
| `notification_in_use` | 다른 번호표가 이미 같은 토큰을 등록함 | 새 수신기를 시작(새 GUID 토큰)하거나 `status` 폴링으로 대체 |
| `queue_busy` | 프로세스 간 저장소 뮤텍스 대기 시간 초과(15초) | 일시적 경합 — 간격을 두고 재시도하며 `status`로 확인 |
| `state_corrupt` | `tickets.json`을 읽을 수 없거나 무결성 검사 실패(fail-closed) | 변경 재시도나 파일 직접 수정 금지; 중단 후 사용자에게 `Window > AI Agent Coordination`에서 점검/초기화 요청 |
| `storage_error` | `Library/UnityAgentCoordination` 접근 중 I/O 또는 권한 오류 | Editor 작업을 중단하고 사용자에게 오류 보고 |
| `queue_full` | 번호표 순번 카운터 한계 도달 | 중단 후 사용자에게 보고(운영자 대기열 초기화 필요) |

## 브리지 및 전송 진입점

이 프로토콜은 특정 브리지나 내장 MCP에 종속되지 않습니다. 대상 Editor 내부의 `Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)`에 JSON 명령을 전달하고 `.ToJson()` 결과를 반환받으면 어떤 브리지에서도 동작합니다.

### Unity CLI + Unity Pipeline (여러 Editor가 열려 있을 때 권장)

매 호출마다 `--project-path`로 대상이 고정됩니다.

```bash
unity status --project-path "<Unity-project-path>"
```

`unity command --project-path "<Unity-project-path>" script eval`에 아래 C# 본문을 전달합니다(`enqueue`, `acquire`, `release`, `cancel`에 맞게 필드를 채워 사용).

```csharp
var command = new Olivecrow.UnityAgentCoordination.CoordinationCommand
{
    Action = "status",
    ProjectPath = @"<Unity-project-path>"
};
string json = Olivecrow.UnityAgentCoordination.QueueJson.Serialize(command);
return Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter
    .ExecuteProjectJson(json).ToJson();
```

### Unity MCP 서버 (Coplay MCP 및 기타 Unity MCP 브리지)

- **Coplay MCP (선택형 기본 포함 어댑터):** `manage_unity_project_tickets`에 `project_path`와 명령 필드를 전달합니다.
- **오래된 Coplay MCP 스키마 우회:** 도구 스키마가 `project_path`, 메타데이터 필드, `notification_token`을 거부하면 `execute_custom_tool`을 호출하거나(내부적으로 `ExecuteProjectJson` 경로 검증 수행) Unity CLI `--project-path`로 전환하거나 재연결합니다.
  ```json
  {
    "tool_name": "manage_unity_project_tickets",
    "parameters": {
      "action": "status",
      "project_path": "/abs/path/to/unity-project"
    }
  }
  ```
- **기타 Unity MCP 서버 및 커스텀 브리지:** 브리지의 C# 평가 기능이나 커스텀 도구 실행 경로로 `Olivecrow.UnityAgentCoordination.Editor.UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)`을 호출하고 `.ToJson()`을 반환합니다.

### 금지된 레거시 폴백 (v0.7.1 이하)

구버전 Coplay 도구 `manage_unity_agent_coordination`이나 `UnityAgentCoordinationCommandRouter.ExecuteJson(string)`으로 폴백하지 마세요. 여러 Unity 프로젝트가 서로 다른 패키지 버전으로 동시에 열려 있을 때 v0.7.1 이하 Editor는 레거시 진입점에서 `project_path`를 무시하므로 엉뚱한 프로젝트 대기열을 조용히 변경할 수 있습니다. 현재 버전에서는 모든 공개 변경 경로가 `project_path`를 강제하며, `ExecuteProjectJson`과 `manage_unity_project_tickets`는 구버전 Editor에서 메서드/도구 조회 단계에서 즉시 실패(fail-closed)합니다. 의도한 대상 프로젝트 자체가 v0.7.1 이하라면 사용자에게 패키지 업그레이드를 요청하세요.

### 모든 Editor 작업에서의 대상 Editor 지정

조회·저장·편집·정리를 포함한 모든 Editor 작업에서 Unity CLI `--project-path`, 호출별 인스턴스 선택자, 전용 연결, 또는 환경/데스크톱 조회 도구(프로세스·창 조회, computer use 등)를 활용해 의도한 프로젝트의 Editor를 정확히 식별하고 접근합니다. 공유 연결에서 `set_active_instance` 호출 후 별도 작업을 이어가는 방식은 그사이 다른 Editor로 대상이 바뀔 수 있으므로 의존하지 마세요.

## 선택형 로컬 알림 수신기 (`wait_for_turn.ps1`)

PowerShell 7(`pwsh`)과 **프로세스를 유지한 채 첫 번째 stdout 줄을 읽을 수 있는 백그라운드/유지형 셸 세션**이 모두 있을 때만 사용하세요. 동기 실행하면 `enqueue` 전에 타임아웃까지 블로킹됩니다.

```powershell
pwsh -NoProfile -File "<Unity-project-path>/.agents/skills/unity-agent-coordination/scripts/wait_for_turn.ps1" -ProjectPath "<Unity-project-path>" -Timeout 120
```

- Windows에서도 `pwsh`를 사용하며, 사용할 수 없거나 스크립트 실행이 차단되면 실행 정책을 변경하지 말고 `status` 폴링으로 대체합니다.
- `<Unity-project-path>/Library` 읽기 권한이 필요합니다.
- `enqueue` 응답에서 이미 `queue.next_ticket_id == ticket.ticket_id`라면 수신기를 종료하고 즉시 `acquire`를 시도합니다.
- **수신기 타임아웃만으로 대기 번호표를 취소하지 마세요** — 취소하면 FIFO 순번을 잃습니다. `status`로 확인한 뒤 폴링으로 전환하세요(`enqueue` 재시도는 원래 토큰을 유지하므로 새 토큰을 등록하려는 의도적 경우에만 먼저 취소합니다).
- 알림은 보장이 없는 힌트이며 점유 권한이 아니고, 이미 종료된 에이전트 턴을 다시 깨울 수 없습니다.

| 수신기 stdout JSON | 종료 코드 | 의미 / 다음 조치 |
| --- | --- | --- |
| `{"event":"ready","notification_token":"<32-hex>"}` | *(실행 중)* | `notification_token`을 `enqueue`에 포함하고 대기 중 프로세스 유지 |
| `{"event":"turn","ticket_id":"<id>"}` | `0` | 차례가 왔을 가능성이 있음 — `status`로 `next_ticket_id` 확인 후 `acquire` |
| `{"event":"timeout"}` | `2` | 시간 초과 — `status`로 확인 후 폴링으로 전환(번호표 유지) |
| 오류 / 예기치 않은 종료 | 0이 아님 (예: `1`) | 수신기 중단 — `status`로 확인 후 폴링으로 대체 |

## 준비 상태, 지속성, 운영자 복구

- **Editor 준비 상태:** Unity 라우터는 컴파일·에셋 import/갱신·플레이어 빌드·Play Mode 전환 중에 **새 `acquire`**를 거절(`editor_busy`)합니다. 안정된 Play Mode에서는 점유할 수 있습니다. 점유 실패는 번호표를 삭제하거나 순서를 바꾸지 않으며, 같은 턴 안에서 소유 세션이 이미 `active`인 자기 번호표에 `acquire`를 재시도하는 것은 안전합니다.
- **도메인 재로드:** 대기열 상태는 `Library/UnityAgentCoordination/tickets.json`에 보존되어 컴파일과 domain reload를 지나도 유지되며, 컴파일 때문에 활성 번호표가 자동 반납되지 않습니다. `Library/UnityAgentCoordination` 내부 파일을 직접 읽거나 쓰지 마세요.
- **운영자 복구 (AI 프로토콜 외부):** 세션이 사라져도 번호표는 유지됩니다. 사용자는 `Window > AI Agent Coordination`에서 **Cancel Ticket**으로 번호표 하나를 취소하거나(활성 번호표는 해당 세션의 Editor 사용 종료 확인 후), **Reset Abandoned Queue**로 대기열 전체를 초기화할 수 있습니다. 손상된 상태 파일은 소유권을 조용히 폐기하지 않고 오류로 중단하며, 확인된 초기화 시 원본을 `tickets.json` 옆의 고유한 `*.corrupt` 파일에 백업합니다.

## 패키지 저장소 및 업데이트 확인

- **Git URL:** `https://github.com/olivecrow/Unity-Agent-Coordination.git` (UPM 태그 형식: `https://github.com/olivecrow/Unity-Agent-Coordination.git#v<version>`)
- **릴리즈:** `https://github.com/olivecrow/Unity-Agent-Coordination/releases`
- **업데이트 안내 (선택적·비차단):** 네트워크/Git 접근이 가능할 때 대화당 1회 정도 설치된 `com.olivecrow.unity-agent-coordination` 버전과 최신 `vX.Y.Z` 태그(예: `git ls-remote --tags --refs https://github.com/olivecrow/Unity-Agent-Coordination.git`)를 비교할 수 있습니다. 새 버전이 있으면 현재 버전과 최신 버전을 알리고 업데이트 의향을 사용자에게 물어봅니다. 사용자 동의 없이 자동 업데이트하거나, 확인 실패로 작업을 막거나, `active`/`waiting` 번호표를 보유한 채로 질문을 위해 멈추지 마세요.
