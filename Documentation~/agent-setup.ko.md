# 에이전트 설정

[English](agent-setup.md) | [한국어](agent-setup.ko.md)

## 프로젝트 전용 에이전트 스킬

패키지 import와 컴파일 후 Editor 초기화가 `Skills~/unity-agent-coordination`을 해당 Unity 프로젝트의 `.agents/skills/unity-agent-coordination`에 복사합니다. 전역 스킬이나 `AGENTS.md` 자동 수정은 필요하지 않습니다. 미수정 관리 파일만 갱신하고 사용자 수정과 비관리 스킬은 경고와 함께 보존합니다. 정상적인 Package Manager 제거에서는 미수정 패키지 관리 파일을 정리합니다. Unity가 닫힌 상태에서 제거하면 프로젝트 스킬이 남을 수 있지만 패키지가 없으면 해당 스킬은 번호표 절차를 실행하지 않습니다.

기존 전역본은 프로젝트 스킬이 생성된 것을 확인한 뒤 정리합니다. 생성 파일의 커밋/ignore 여부는 프로젝트의 일반 운영 방식으로 정하며 번호표 소유권과는 무관합니다.

패키지 갱신 후 생성된 스킬에 `manage_unity_project_tickets`와 `ExecuteProjectJson`, 레거시 v0.7.1 진입점 폴백 금지, Editor 대상 지정, 전체 저장(`File > Save`), 단일 턴 정리, 그리고 `https://github.com/olivecrow/Unity-Agent-Coordination.git` 기준 새 버전 확인 및 업데이트 의향 질문 지침이 포함됐는지 확인합니다. 사용자 수정 때문에 갱신되지 않았다면 해당 수정과 새 지침을 병합합니다.

## 사용 가능한 Unity 브리지 선택

이 패키지는 특정 브리지나 내장 MCP 서버에 종속되지 않습니다. 대상 Unity Editor를 식별하고 그 Editor 안에서 `UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)`(또는 선택형 Coplay MCP 도구 `manage_unity_project_tickets`)을 호출해 안전하게 작업할 수 있다면 어떤 구성된 브리지나 환경 도구든 사용할 수 있습니다. 모든 명령에 대상 Unity 프로젝트 폴더의 절대 경로(`project_path`)를 함께 전달하고, `status` 및 이후 응답의 `project_path`가 대상 프로젝트와 일치하는지 확인합니다. 한 경로가 실패하거나 `project_mismatch`가 반환되면 해당 Editor에 연결되는 다른 브리지나 대상 지정 수단으로 전환합니다. 브리지를 바꿔도 `session_id`와 `ticket_id`는 그대로 유지하며, 명령 응답이 없거나 불명확하면 재시도 전에 `status`로 현재 상태를 확인합니다.

- **Unity CLI와 Unity Pipeline** *(여러 Unity Editor가 동시에 열려 있을 때 매 호출마다 `--project-path`로 대상이 고정되므로 권장)*. `unity status --project-path "<Unity-project-path>"`로 연결을 확인합니다. `unity command --project-path "<Unity-project-path>" script eval`에 아래 C# 코드를 전달하면 대기열을 조회할 수 있습니다.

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

- **Unity MCP 서버 (Coplay MCP 및 기타 Unity MCP 브리지)**. 패키지는 `manage_unity_project_tickets`를 제공하는 선택형 Coplay MCP 어댑터를 포함합니다. 대상 프로젝트의 절대 경로 `project_path`를 전달해 호출하고 응답의 폴더를 확인합니다(오래된 스키마가 새 파라미터를 거부하면 `execute_custom_tool`을 사용합니다). 다른 Unity MCP 서버나 커스텀 브리지도 C# 평가 또는 커스텀 도구 실행 경로를 통해 같은 JSON 명령을 `UnityAgentCoordinationCommandRouter.ExecuteProjectJson(string)`으로 전달할 수 있습니다.
- **레거시 v0.7.1 진입점 폴백 금지.** `manage_unity_agent_coordination` 도구나 `UnityAgentCoordinationCommandRouter.ExecuteJson(string)`으로 폴백하지 마세요. 여러 Unity 프로젝트가 서로 다른 패키지 버전으로 열려 있을 때 v0.7.1 이하 Editor는 레거시 진입점에서 `project_path`를 무시하므로 다른 프로젝트의 대기열을 조용히 변경할 수 있습니다. 의도한 대상 프로젝트 자체가 v0.7.1 이하라면 해당 프로젝트의 패키지를 업그레이드하세요.

조회·저장·편집·정리를 포함한 모든 Editor 작업에서 Unity CLI `--project-path`, 호출별 인스턴스 선택자, 전용 연결, 또는 환경/데스크톱 조회 도구(프로세스·창 조회, computer use 등)를 활용해 열린 Editor 중 의도한 프로젝트를 정확히 식별하고 접근합니다. 공유 연결에서 `set_active_instance`와 별도 작업 호출을 분리해 실행하면 그사이 대상이 바뀔 수 있으므로 의존하지 않습니다. 사용 가능한 어떤 브리지나 환경 도구로도 대상 Editor를 안전하게 식별·조정·접근할 수 없을 때만 작업을 중단하고 사용자에게 보고합니다.

`.agents/skills/`를 읽지 않는 에이전트는 프로젝트 지침에서 [프로토콜](mcp-protocol.ko.md)을 연결하면 됩니다. 충돌하지 않는 고유 `session_id`로 번호표를 발급하고 자기 차례를 기다린 뒤 현재 활성 대화 턴 안에서만 점유·사용합니다. 작업 시작 전과 반납 전에는 주어진 환경에서 사용 가능하며 간단한 방법으로 Editor 전체 저장(`File > Save` 및 Shader Graph 등 열린 창 저장; Play Mode에서는 씬 저장 생략)을 실행합니다. finally/정리 단계에서 자신이 시작한 작업을 완료하거나 안전하게 중단한 뒤 사용 중인 번호표는 반납하고 대기 중인 번호표는 취소하며, 턴을 끝내거나 사용자의 응답·확인·승인을 기다리기 전에 제거 여부까지 확인합니다. 실패하거나 같은 대화에서 작업을 계속할 예정이어도 같으며, `session_id`는 유지할 수 있지만 재개 시 새 번호표를 발급받습니다. 정리 결과가 불명확하면 `status`로 확인하고 미해결 상태를 반납 완료로 보고하지 않습니다. 모든 참여자가 이 약속을 지켜야 하며, 다른 브리지 명령을 가로채지 않고 패키지는 턴 종료나 사용자 입력 대기를 감지할 수 없습니다.

에이전트는 발급 전에 `program`, `model`, `reasoning_effort`, `session_name`을 조회하고 네 필드를 모두 보내야 합니다. 현재 런타임/세션 컨텍스트와 호스트가 공식 제공하는 조회 도구·스킬을 확인하고(임의의 로컬 사용자 프로필 파일 탐색 금지), 확인 후에도 알 수 없는 값만 `Unknown`으로 보냅니다. 점유 전에는 반환된 번호표에 네 값이 올바르게 기록됐는지 확인합니다. API 스키마는 기존 클라이언트 호환성을 위해 누락을 계속 허용합니다. 이전 세션 종료 후 패키지·브리지·스킬을 함께 갱신하며, 이전 작업 등록과 검증 API는 제거됐습니다.
