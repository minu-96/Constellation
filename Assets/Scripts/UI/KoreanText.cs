namespace Constellation
{
    /// <summary>
    /// 한국어 조사 고르기. 별자리 이름은 AI가 지어서 받침이 있는지 미리 알 수 없다.
    /// </summary>
    public static class KoreanText
    {
        /// <summary>마지막 글자에 받침이 있으면 true. 한글이 아니면 false(받침 없음으로 본다).</summary>
        public static bool HasFinalConsonant(string word)
        {
            if (string.IsNullOrEmpty(word))
                return false;
            char last = word[word.Length - 1];
            if (last < '가' || last > '힣')
                return false;
            return (last - '가') % 28 != 0;
        }

        /// <summary>이/가</summary>
        public static string SubjectParticle(string word)
        {
            return HasFinalConsonant(word) ? "이" : "가";
        }

        /// <summary>은/는</summary>
        public static string TopicParticle(string word)
        {
            return HasFinalConsonant(word) ? "은" : "는";
        }

        /// <summary>을/를</summary>
        public static string ObjectParticle(string word)
        {
            return HasFinalConsonant(word) ? "을" : "를";
        }
    }
}
