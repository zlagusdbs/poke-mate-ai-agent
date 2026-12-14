# 이 저장소에서 일할 때
공개 저장소다.  
README 의 "올리기 전에" 를 지킨다.

- 코드·테스트·문서·커밋 메시지·브랜치 이름·PR 제목과 본문에 회사·사내 시스템 이름, 실제 저장소·조직 이름, 실제 Jira 키, 회사 메일 주소를 쓰지 않는다.
- 테스트와 예시에는 지어낸 값(`sample-*`, `example-*`, `acme`, `NOVA-1`)을 쓴다. 회사 값은 `local/` 에만 둔다.
- push 전에 `git config core.hooksPath` 가 `.githooks` 인지, `local/banned-terms.txt` 가 있는지 확인한다. 둘 중 하나라도 없으면 push 하지 말고 사람에게 알린다.
- `git push --no-verify` 는 쓰지 않는다.
- 커밋 작성자는 GitHub noreply 주소로 둔다. `git config user.email` 이 회사 메일이면 커밋하지 말고 사람에게 알린다.
- macOS(`app-mac`)와 Windows(`app-win`) 중 한쪽만 고쳤으면 다른 쪽도 같게 고치거나, 고치지 않은 이유를 PR 본문에 적는다.
