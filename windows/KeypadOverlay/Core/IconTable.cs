namespace Keypad.Core
{
    public sealed class IconDef
    {
        public readonly string Name, Category, Title, Path; // Path: 24×24 칸에 두께 2인 선으로 그리는 그림
        public readonly string[] Keywords;
        public IconDef(string name, string category, string title, string path, params string[] keywords) { Name = name; Category = category; Title = title; Path = path; Keywords = keywords; }
    }

    // 아이콘 표. 그림 외에는 shared/icons.json과 같아야 하며, 테스트가 이를 확인한다.
    // 그림은 Windows 버전마다 글꼴이 달라 직접 그렸다.
    public static class IconTable
    {
        // 표에 없는 그림
        public const string TurnLeft = "M4 12a8 8 0 1 0 2.5 -5.8L4 8.5M4 3.5v5h5", Wand = "M4 20l10 -10M18 3v4M16 5h4M20 12v3M18.5 13.5h3M9 3v3M7.5 4.5h3", Check = "M5 12.5l5 5l9 -11";

        public static readonly IconDef[] Icons =
        {
            new IconDef("undo", "편집", "실행 취소", "M8 5L3 10L8 15M3 10h11a5 5 0 0 1 0 10h-4", "실행 취소", "되돌리기", "undo", "revert"),
            new IconDef("redo", "편집", "다시 실행", "M16 5L21 10L16 15M21 10h-11a5 5 0 0 0 0 10h4", "다시 실행", "redo"),
            new IconDef("copy", "편집", "복사", "M9 9h11v11h-11zM5 15h-1v-11h11v1", "복사", "copy"),
            new IconDef("paste", "편집", "붙여넣기", "M9 4h-4v17h14v-17h-4M9 2.5h6v4h-6z", "붙여넣기", "붙이기", "paste"),
            new IconDef("cut", "편집", "오려두기", "M20 4L8.1 15.9M14.5 14.5L20 20M8.1 8.1L12 12M9 6a3 3 0 1 1 -6 0a3 3 0 1 1 6 0M9 18a3 3 0 1 1 -6 0a3 3 0 1 1 6 0", "오려두기", "잘라내기", "cut"),
            new IconDef("select_all", "편집", "전체 선택", "M3 6l1.5 1.5l3 -3M3 12.5l1.5 1.5l3 -3M3 19l1.5 1.5l3 -3M11 6h10M11 12.5h10M11 19h10", "전체 선택", "select all"),
            new IconDef("delete", "편집", "삭제", "M3 6h18M8 6v-3h8v3M5.5 6l1 15h11l1 -15M10 10.5v6M14 10.5v6", "삭제", "지우기", "delete", "remove"),
            new IconDef("edit", "편집", "수정", "M16.5 3.5l4 4L8 20l-5 1l1 -5zM13.5 6.5l4 4", "수정", "편집", "이름 바꾸기", "edit", "rename"),
            new IconDef("find", "편집", "찾기", "M18 11a7 7 0 1 1 -14 0a7 7 0 1 1 14 0M16 16l5 5", "찾기", "검색", "find", "search"),
            new IconDef("replace", "편집", "바꾸기", "M3 8h17M16 4l4 4l-4 4M21 16h-17M8 12l-4 4l4 4", "바꾸기", "교체", "replace"),
            new IconDef("bold", "편집", "굵게", "M7 4h6.5a4 4 0 0 1 0 8h-6.5zM7 12h7.5a4 4 0 0 1 0 8h-7.5z", "굵게", "bold"),
            new IconDef("list", "편집", "목록", "M9 6h12M9 12h12M9 18h12M4 6h0.01M4 12h0.01M4 18h0.01", "목록", "리스트", "list"),
            new IconDef("save", "파일", "저장", "M4 4h13l3 3v13h-16zM8 4v5h7v-5M7 20v-7h10v7", "저장", "save"),
            new IconDef("open", "파일", "열기", "M3 19v-14h6l2.5 3h9.5v11z", "열기", "폴더", "리소스", "open", "folder"),
            new IconDef("new", "파일", "새로 만들기", "M12 5v14M5 12h14", "새로 만들기", "추가", "새 파일", "new", "add"),
            new IconDef("file", "파일", "파일", "M6 3h8l5 5v13h-13zM14 3v5h5", "파일", "문서", "file"),
            new IconDef("print", "파일", "인쇄", "M7 8v-5h10v5M7 17h-3v-9h16v9h-3M7 14h10v7h-10z", "인쇄", "프린트", "print"),
            new IconDef("share", "파일", "공유", "M12 15v-12M7 8l5 -5l5 5M5 12v9h14v-9", "공유", "내보내기", "share", "export"),
            new IconDef("import", "파일", "가져오기", "M12 3v9M8.5 8.5l3.5 3.5l3.5 -3.5M3 14h5l1.5 3h5l1.5 -3h5v7h-18z", "가져오기", "import"),
            new IconDef("attach", "파일", "첨부", "M20 11l-8.5 8.5a5 5 0 0 1 -7 -7L13 4a3.5 3.5 0 0 1 5 5l-8.5 8.5a1.8 1.8 0 0 1 -2.5 -2.5L14.5 7.5", "첨부", "attach"),
            new IconDef("mail", "파일", "메일", "M3 5h18v14h-18zM3 6l9 7l9 -7", "메일", "이메일", "mail", "email"),
            new IconDef("sync", "개발", "동기화", "M20 11a8 8 0 0 0 -14.5 -3.5L4 9M4 4v5h5M4 13a8 8 0 0 0 14.5 3.5L20 15M20 20v-5h-5", "동기화", "싱크", "sync"),
            new IconDef("update", "개발", "업데이트", "M21 12a9 9 0 1 1 -18 0a9 9 0 1 1 18 0M12 7.5v9M8.5 13l3.5 3.5l3.5 -3.5", "업데이트", "업뎃", "내려받기", "다운로드", "update", "download"),
            new IconDef("commit", "개발", "커밋", "M21 12a9 9 0 1 1 -18 0a9 9 0 1 1 18 0M8 12.5l3 3l5 -6", "커밋", "commit"),
            new IconDef("push", "개발", "푸시", "M21 12a9 9 0 1 1 -18 0a9 9 0 1 1 18 0M12 16.5v-9M8.5 11l3.5 -3.5l3.5 3.5", "푸시", "업로드", "올리기", "push", "upload"),
            new IconDef("pull", "개발", "풀", "M12 3v13M7 11l5 5l5 -5M5 21h14", "풀 받기", "pull", "fetch"),
            new IconDef("branch", "개발", "브랜치", "M6 3v12M9 18a3 3 0 1 1 -6 0a3 3 0 1 1 6 0M21 6a3 3 0 1 1 -6 0a3 3 0 1 1 6 0M18 9a9 9 0 0 1 -9 9", "브랜치", "체크아웃", "branch", "checkout", "switch"),
            new IconDef("merge", "개발", "병합", "M9 6a3 3 0 1 1 -6 0a3 3 0 1 1 6 0M21 18a3 3 0 1 1 -6 0a3 3 0 1 1 6 0M6 9v12M6 9a9 9 0 0 0 9 9", "병합", "머지", "merge"),
            new IconDef("compare", "개발", "비교", "M3 4h18v16h-18zM12 4v16", "비교", "diff", "compare"),
            new IconDef("history", "개발", "기록", "M4 12a8.5 8.5 0 1 0 2.5 -6L4 8.5M4 3.5v5h5M12.5 8v4.5l3 2", "기록", "이력", "로그", "history", "log"),
            new IconDef("comment", "개발", "주석", "M3 4h18v13h-9l-5 4v-4h-4zM7.5 8.5h9M7.5 12.5h6", "주석", "댓글", "comment"),
            new IconDef("format", "개발", "코드 정리", "M4 5h16M4 10h10M4 15h16M4 20h10", "코드 정리", "정렬", "포맷", "format"),
            new IconDef("code", "개발", "코드", "M8 6l-6 6l6 6M16 6l6 6l-6 6M13.5 4l-3 16", "코드", "선언", "구현", "code", "definition"),
            new IconDef("run", "개발", "실행", "M7 4l13 8l-13 8z", "실행", "run", "start"),
            new IconDef("debug", "개발", "디버그", "M8 10a4 4 0 0 1 8 0v5a4 4 0 0 1 -8 0zM9.5 6.5L7.5 4M14.5 6.5L16.5 4M3 12.5h5M16 12.5h5M4 20l4.3 -3M20 20l-4.3 -3M4 7l4 2.5M20 7l-4 2.5", "디버그", "디버깅", "debug"),
            new IconDef("stop", "개발", "중지", "M6 6h12v12h-12z", "중지", "멈춤", "stop"),
            new IconDef("build", "개발", "빌드", "M4 7v-4h10a5 5 0 0 1 5 5h-5v-1zM9 7v14M13 7v14M9 21h4", "빌드", "컴파일", "build", "compile"),
            new IconDef("test", "개발", "테스트", "M9 3h6M10 3v6L4.5 19a1.5 1.5 0 0 0 1.5 2h12a1.5 1.5 0 0 0 1.5 -2L14 9v-6M7.5 15h9", "테스트", "시험", "test"),
            new IconDef("terminal", "개발", "터미널", "M3 4h18v16h-18zM7 9l3 3l-3 3M13 15h4", "터미널", "콘솔", "terminal", "console"),
            new IconDef("database", "개발", "데이터베이스", "M20 6a8 3 0 1 1 -16 0a8 3 0 1 1 16 0M4 6v12a8 3 0 0 0 16 0v-12M4 12a8 3 0 0 0 16 0", "데이터베이스", "쿼리", "sql", "db", "database", "query"),
            new IconDef("deploy", "개발", "배포", "M12 3l9 4.5v9l-9 4.5l-9 -4.5v-9zM3 7.5l9 4.5l9 -4.5M12 12v9", "배포", "릴리스", "deploy", "release"),
            new IconDef("volume_up", "미디어", "볼륨 올리기", "M3 9h4l5 -4v14l-5 -4h-4zM18.5 9.5v5M16 12h5", "볼륨 올리기", "소리 크게", "volume up"),
            new IconDef("volume_down", "미디어", "볼륨 내리기", "M3 9h4l5 -4v14l-5 -4h-4zM16 12h5", "볼륨 내리기", "소리 작게", "volume down"),
            new IconDef("volume", "미디어", "볼륨", "M3 9h4l5 -4v14l-5 -4h-4zM15.5 9a4.5 4.5 0 0 1 0 6M18.5 6a9 9 0 0 1 0 12", "볼륨", "소리", "volume"),
            new IconDef("mute", "미디어", "음소거", "M3 9h4l5 -4v14l-5 -4h-4zM16 9.5l5 5M21 9.5l-5 5", "음소거", "mute"),
            new IconDef("play", "미디어", "재생", "M4 5l9 7l-9 7zM17 5v14M21 5v14", "재생", "일시정지", "play", "pause"),
            new IconDef("next_track", "미디어", "다음 곡", "M5 5l11 7l-11 7zM19.5 5v14", "다음 곡", "next track"),
            new IconDef("previous_track", "미디어", "이전 곡", "M19 5l-11 7l11 7zM4.5 5v14", "이전 곡", "previous track"),
            new IconDef("mic", "미디어", "마이크", "M9 6a3 3 0 0 1 6 0v6a3 3 0 0 1 -6 0zM5 11.5a7 7 0 0 0 14 0M12 18.5v3.5M8.5 22h7", "마이크", "mic"),
            new IconDef("camera", "미디어", "카메라", "M2.5 6h13v12h-13zM15.5 10.5l6 -3.5v10l-6 -3.5", "카메라", "회의", "화상", "camera", "video", "zoom meeting"),
            new IconDef("zoom_in", "창과 화면", "확대", "M18 11a7 7 0 1 1 -14 0a7 7 0 1 1 14 0M16 16l5 5M11 8v6M8 11h6", "확대", "zoom in"),
            new IconDef("zoom_out", "창과 화면", "축소", "M18 11a7 7 0 1 1 -14 0a7 7 0 1 1 14 0M16 16l5 5M8 11h6", "축소", "zoom out"),
            new IconDef("zoom_reset", "창과 화면", "원래 크기", "M18 11a7 7 0 1 1 -14 0a7 7 0 1 1 14 0M16 16l5 5M9.5 9l1.8 -1v6", "원래 크기", "원래대로", "zoom reset"),
            new IconDef("refresh", "창과 화면", "새로고침", "M20 12a8 8 0 1 1 -2.5 -5.8L20 8.5M20 3.5v5h-5", "새로고침", "refresh", "reload"),
            new IconDef("close", "창과 화면", "닫기", "M6 6l12 12M18 6l-12 12", "닫기", "close"),
            new IconDef("window", "창과 화면", "창", "M3 4h18v16h-18zM3 9h18", "새 창", "창 전환", "window"),
            new IconDef("tab", "창과 화면", "탭", "M2 20h20M5 20v-12a3 3 0 0 1 3 -3h8a3 3 0 0 1 3 3v12M9 10h6", "새 탭", "탭", "tab"),
            new IconDef("fullscreen", "창과 화면", "전체 화면", "M14 3h7v7M21 3l-7 7M10 21h-7v-7M3 21l7 -7", "전체 화면", "full screen", "fullscreen"),
            new IconDef("screenshot", "창과 화면", "화면 캡처", "M8 3h-5v5M16 3h5v5M8 21h-5v-5M16 21h5v-5M15.5 12a3.5 3.5 0 1 1 -7 0a3.5 3.5 0 1 1 7 0", "캡처", "캡쳐", "스크린샷", "screenshot", "capture"),
            new IconDef("back", "창과 화면", "뒤로", "M15 4l-8 8l8 8", "뒤로", "이전", "back", "previous"),
            new IconDef("forward", "창과 화면", "앞으로", "M9 4l8 8l-8 8", "앞으로", "다음", "forward", "next"),
            new IconDef("home", "창과 화면", "홈", "M3 11.5l9 -7.5l9 7.5M5.5 9.5v10.5h13v-10.5M10 20v-6h4v6", "홈", "home"),
            new IconDef("settings", "창과 화면", "설정", "M3 7h9M18 7h3M18 7a3 3 0 1 1 -6 0a3 3 0 1 1 6 0M3 17h3M12 17h9M12 17a3 3 0 1 1 -6 0a3 3 0 1 1 6 0", "설정", "환경설정", "settings", "preferences"),
            new IconDef("lock", "창과 화면", "잠금", "M5 11h14v10h-14zM8 11v-3.5a4 4 0 0 1 8 0v3.5M12 15v2", "잠금", "lock"),
            new IconDef("star", "기타", "별", "M12 3l2.8 5.8l6.2 0.9l-4.5 4.4l1.1 6.3l-5.6 -3l-5.6 3l1.1 -6.3l-4.5 -4.4l6.2 -0.9z", "즐겨찾기", "북마크", "favorite", "bookmark"),
            new IconDef("calendar", "기타", "달력", "M4 5h16v16h-16zM4 10h16M8 3v4M16 3v4", "달력", "일정", "캘린더", "calendar"),
            new IconDef("chat", "기타", "대화", "M3 4h12v9h-7l-3 3v-3h-2zM19 9h2v9h-2v3l-3 -3h-5v-1.5", "채팅", "대화", "메신저", "chat"),
            new IconDef("web", "기타", "웹", "M21 12a9 9 0 1 1 -18 0a9 9 0 1 1 18 0M3 12h18M12 3a13 13 0 0 1 0 18M12 3a13 13 0 0 0 0 18", "브라우저", "웹", "번역", "web", "browser"),
            new IconDef("calculator", "기타", "계산기", "M5 3h14v18h-14zM8.5 7h7M8.5 12h0.01M12 12h0.01M15.5 12h0.01M8.5 16.5h0.01M12 16.5h0.01M15.5 16.5h0.01", "계산기", "calculator"),
            new IconDef("keyboard", "기타", "키보드", "M2 6h20v12h-20zM6 10h0.01M10 10h0.01M14 10h0.01M18 10h0.01M8 14h8", "키보드", "한영", "keyboard"),
            new IconDef("help", "기타", "도움말", "M21 12a9 9 0 1 1 -18 0a9 9 0 1 1 18 0M9.3 9.5a2.8 2.8 0 1 1 4 2.5c-0.9 0.5 -1.3 1 -1.3 2M12 17h0.01", "도움말", "help"),
            new IconDef("heart", "기타", "하트", "M12 20.5l-8 -8a4.9 4.9 0 0 1 8 -5.5a4.9 4.9 0 0 1 8 5.5z", "좋아요", "like"),
        };
    }
}
