namespace Constellation
{
    /// <summary>
    /// 세션 상태. 한 방향으로만 지나간다(docs/spec.md "상태 정의").
    /// 나만의 별자리: KeywordSelect → Drawing → Capture → AiRequest → Result → Card
    /// 진짜 별자리: RealSelect → RealTrace → RealFly → RealStory → RealEnd
    /// </summary>
    public enum SessionState
    {
        Idle,
        HandCheck,
        KeywordSelect,
        Drawing,
        Capture,
        AiRequest,
        Result,
        Card,
        /// <summary>나만의 별자리 / 진짜 별자리 중 고르기</summary>
        ModeSelect,
        /// <summary>오늘 밤 보이는 진짜 별자리 3개 중 고르기</summary>
        RealSelect,
        /// <summary>깜빡이는 별을 차례로 집어 진짜 별자리를 따라 잇기</summary>
        RealTrace,
        /// <summary>완성한 별자리를 오늘 밤 하늘의 실제 자리로 돌려보내기</summary>
        RealFly,
        /// <summary>그 별자리의 옛이야기</summary>
        RealStory,
        /// <summary>몇 번째로 찾았는지와 주소 안내, 나만의 별자리로 이어 하기</summary>
        RealEnd
    }
}
