using System.Globalization;
using System.Speech.Recognition;
using System.Text.RegularExpressions;

namespace Ultron
{
    internal static class SpeechVocabulary
    {
        private const string AcronymQuestions = "Acronym questions";
        private static readonly string[][] Terms =
        {
            new[] { "TTS", "T T S", "tee tee ess" },
            new[] { "STT", "S T T", "ess tee tee" },
            new[] { "LLM", "L L M", "ell ell em" },
            new[] { "AI", "A I", "ay eye" },
            new[] { "API", "A P I", "ay pee eye" },
            new[] { "POC", "P O C", "pee oh see" },
            new[] { "NLP", "N L P", "en ell pee" },
            new[] { "ASR", "A S R", "ay ess ar" }
        };

        internal static void Load(SpeechRecognitionEngine engine)
        {
            engine.LoadGrammar(new DictationGrammar());
            CultureInfo culture = engine.RecognizerInfo.Culture;
            if (culture.TwoLetterISOLanguageName != "en")
                return;

            var questions = new Choices();
            foreach (string[] term in Terms)
            {
                var pronunciations = new Choices(term);
                AddQuestion(questions, new[] { "what is", "what's" }, pronunciations, "", "What is " + term[0] + "?");
                AddQuestion(questions, new[] { "what does" }, pronunciations, "stand for", "What does " + term[0] + " stand for?");
                AddQuestion(questions, new[] { "explain" }, pronunciations, "", "Explain " + term[0] + ".");
            }

            var builder = new GrammarBuilder(questions) { Culture = culture };
            engine.LoadGrammar(new Grammar(builder) { Name = AcronymQuestions, Priority = 1 });
        }

        private static void AddQuestion(Choices questions, string[] starts, Choices terms, string ending, string normalized)
        {
            var phrase = new GrammarBuilder(new Choices(starts));
            phrase.Append(terms);
            if (ending.Length != 0)
                phrase.Append(ending);
            questions.Add(new GrammarBuilder(new SemanticResultValue(phrase, normalized)));
        }

        internal static string Transcript(RecognitionResult result)
        {
            if (result.Grammar.Name == AcronymQuestions)
                return result.Semantics.Value as string ?? result.Text;
            return result.Text;
        }

        internal static string NormalizeSpelledAcronyms(string text)
        {
            foreach (string[] term in Terms)
            {
                string variants = Regex.Escape(term[1]) + "|" + Regex.Escape(term[2]);
                text = Regex.Replace(text, @"\b(?:" + variants + @")\b", term[0], RegexOptions.IgnoreCase);
            }
            return text;
        }
    }
}
