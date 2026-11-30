using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace OurTaiko.Tests
{
    // The bridge's replay mode: the page sends the recording as JSON text, and gets the play judged
    // again when it has played to the end.
    public sealed class WebReplayBridgeTests
    {
        [Test] public void TheRecordingIsReadFromJsonTextOrRefused()
        {
            var v1 = WebPlayerBridge.ReadReplay("{\"version\":1,\"audio_offset_ms\":0,\"visual_offset_ms\":0,\"inputs\":[[10,1],[20.5,3]]}");
            Assert.That(v1.Inputs.Count, Is.EqualTo(2));
            var v2 = WebPlayerBridge.ReadReplay("{\"version\":2,\"audio_offset_ms\":0,\"visual_offset_ms\":0,\"inputs\":[],"
                + "\"options\":{\"speed\":20,\"inverse\":true,\"display\":false,\"random\":1,\"flipped\":[1,4]}}");
            Assert.That((v2.Speed, v2.Inverse, v2.Random, v2.Flipped.Count), Is.EqualTo((20, true, 1, 2)));
            foreach (string bad in new[] { null, "", " ", "{", "null", "[]", "{\"version\":3}", "\"text\"" })
                Assert.That(WebPlayerBridge.ReadReplay(bad), Is.Null, bad ?? "null");
        }

        [Test] public void TheSummaryCountsThePlayAndItsTiming()
        {
            var chart = TjaParser.Parse("TITLE:Summary\nBPM:120\nCOURSE:Oni\nLEVEL:1\n#START\n1111,\n5008,\n#END");
            var session = new PlaySession(chart);
            // 10 ms early, 30 ms late (可), on time, and the last note left alone; three roll hits.
            session.Hit(false, chart.Notes[0].Time - 0.010);
            session.Hit(false, chart.Notes[1].Time + 0.030);
            session.Hit(false, chart.Notes[2].Time);
            for (int i = 0; i < 3; i++) session.Hit(false, chart.Notes[4].Time + 0.1 * (i + 1));
            session.Advance(60, false);
            var summary = JObject.Parse(JsonConvert.SerializeObject(WebPlayerBridge.ReplaySummary(session)));
            Assert.That(((int)summary["good"], (int)summary["ok"], (int)summary["bad"], (int)summary["drumroll"]), Is.EqualTo((2, 1, 1, 3)));
            Assert.That((int)summary["score"], Is.EqualTo(session.Score));
            Assert.That(((int)summary["maxCombo"], (int)summary["hits"], (int)summary["early"], (int)summary["late"]), Is.EqualTo((3, 3, 1, 1)));
            Assert.That((double)summary["meanMs"], Is.EqualTo(20 / 3.0).Within(0.01));
            Assert.That((double)summary["deviationMs"], Is.EqualTo(16.99).Within(0.02));
            var empty = JObject.Parse(JsonConvert.SerializeObject(WebPlayerBridge.ReplaySummary(new PlaySession(chart))));
            Assert.That(empty["meanMs"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(empty["deviationMs"].Type, Is.EqualTo(JTokenType.Null));
        }
    }
}
