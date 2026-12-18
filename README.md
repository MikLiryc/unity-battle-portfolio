# Unity Battle Portfolio

1:1 턴제 전투 샘플입니다. 이전 프로젝트에서 맡았던 전투 클라이언트 구조를 줄여서 다시 구성했습니다. 에셋은 기본 도형만 씁니다.

- 전투 FSM: 씬의 큰 흐름은 Stateless 상태 머신으로, 전투 연출은 연출 클래스의 단계 enum으로 나눕니다. 강스킬은 확률로 발동하고, 실패하면 실패 자세를 보인 뒤 일반 스킬을 씁니다.
- 연출 동기화 콜백: 전투 계산은 즉시 끝나지만 연출에는 시간이 걸립니다. 엔진이 다음 타격 콜백과 다음 스킬 콜백을 넘기면 보관했다가, 애니메이션 이벤트나 Timeline 시그널이 올 때 실행합니다.
- 서버와 클라이언트 정합성 검증: 전투가 끝나면 서버 결과와 클라이언트 결과를 항목별로 비교해 다른 항목을 로그로 남깁니다. 서버 쪽 계수만 float로 계산해 잘린 값을 쓴 응답으로 불일치를 재현해 볼 수 있습니다.

![전투 흐름](Docs/images/battle_flow.gif)

## 실행

- Unity 6000.3.30f1에서 `Assets/BattleSample/Scenes/BattleSample.unity`를 열고 재생합니다.
- 에디터에서 Esc를 누르면 인트로 중에는 대치 장면으로 건너뛰고, 전투 중에는 남은 전투를 연출 없이 계산한 뒤 결과로 넘어갑니다.
- 결과 팝업에서 재경기를 고르면 같은 캐릭터로 시드만 1 올려 다시 싸웁니다.
- 불일치 재현: 씬의 `MockBattleServer`에서 응답 JSON을 `battle_legacy_float.json`으로 바꾸고 재생하면, 콘솔에 어긋난 항목이 오류 로그로 나옵니다.
- 씬과 연출 에셋(애니메이션, Timeline, 프리팹)은 `Tools > Battle Sample > Build Sample Scene` 메뉴로 만듭니다. 다시 실행하면 지우고 새로 만듭니다.

![마지막 스킬과 결과](Docs/images/battle_finish.gif)

## 테스트

- 전투 로직: `dotnet test Tests/BattleCommon.Tests`. Unity 없이 실행됩니다.
- 샘플 씬: Unity Test Runner의 PlayMode 테스트로 확인합니다. 전투와 재경기, 여러 시점의 스킵, 불일치 재현 응답을 각각 돌리고, 같은 시드로 돌린 시뮬레이터 결과와 비교합니다.

## 문서

[Docs/설계.md](Docs/설계.md)에 레이어 구조, 상태 흐름, 콜백 체인, 정합성 검증, 폴더 구조를 정리했습니다.

## 사용한 라이브러리

Stateless 5.21.0(Apache-2.0). `Assets/Plugins/Stateless`에 라이선스 문서와 함께 있습니다.
