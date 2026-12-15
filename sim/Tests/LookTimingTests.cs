using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>Job 054: the shaping pass count as data, the build's timing record, and placement never building.</summary>
    public static class LookTimingTests
    {
        static void Refused(string text, string key, string what)
        {
            try { MitoData.Parse(text); }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(key), what + ": the message '" + e.Message + "' names " + key);
                return;
            }
            throw new AssertFailed(what + ": no FormatException");
        }

        /// <summary>The real data with only the first two outline points (the parser needs 24, so they are cut after parsing).</summary>
        static MitoData TwoPointOutline()
        {
            MitoData d = LookFixtures.Data;
            d.Outline.RemoveRange(2, d.Outline.Count - 2);
            return d;
        }

        /// <summary>AC-3: shapePasses is read from the data and checked like endCapRings.</summary>
        [Test]
        public static void ShapePassesIsReadAndChecked()
        {
            Assert.Equal(48, LookFixtures.Data.ShapePasses, "the real data's shapePasses");
            MitoData d24 = MitoData.Parse(LookFixtures.Replace("shapePasses", "shapePasses = 24"));
            Assert.Equal(24, d24.ShapePasses, "shapePasses = 24 is read");
            Assert.Equal(24, MitoModel.Build(d24).Times.Passes, "a model of data with 24 passes runs 24");
            Refused(LookFixtures.Replace("shapePasses", null), "shapePasses", "a missing shapePasses");
            Refused(LookFixtures.Replace("shapePasses", "shapePasses = 7"), "shapePasses", "shapePasses below 8");
            Refused(LookFixtures.Replace("shapePasses", "shapePasses = 97"), "shapePasses", "shapePasses above 96");
            Refused(LookFixtures.Replace("shapePasses", "shapePasses = 12.5"), "shapePasses", "a fractional shapePasses");
        }

        /// <summary>AC-4: the timing record is filled in with a clock, empty without one, and never negative.</summary>
        [Test]
        public static void BuildTimesAreRecorded()
        {
            double now = 0.0;
            BuildTimes t = MitoModel.Build(LookFixtures.Data, () => now += 1.0).Times;
            Assert.Equal(48, t.Passes, "passes with a fake clock");
            Assert.True(t.ShapeMs > 0.0, "ShapeMs = " + t.ShapeMs + " is above 0");
            Assert.True(t.TotalMs >= t.ShapeMs, "TotalMs " + t.TotalMs + " >= ShapeMs " + t.ShapeMs);
            Assert.Equal(t.ShapeMs / 48.0, t.MsPerPass, "MsPerPass = ShapeMs / 48");

            BuildTimes none = MitoModel.Build(LookFixtures.Data, null).Times;
            Assert.Equal(48, none.Passes, "passes without a clock");
            Assert.True(none.ShapeMs == 0.0 && none.TotalMs == 0.0 && none.MsPerPass == 0.0, "a null clock records no times");
            BuildTimes plain = LookFixtures.Look.Model.Times;
            Assert.True(plain.Passes == 48 && plain.ShapeMs == 0.0 && plain.TotalMs == 0.0, "new MitoLook(data) records no times");

            double tick = 0.0;
            BuildTimes two = MitoModel.Build(TwoPointOutline(), () => tick += 1.0).Times;
            Assert.Equal(0, two.Passes, "a 2-point outline skips the shaping");
            Assert.True(two.ShapeMs == 0.0 && two.MsPerPass == 0.0, "a 2-point outline: ShapeMs and MsPerPass are 0");
            Assert.True(!double.IsNaN(two.MsPerPass), "no division by zero");

            double back = 1000.0;
            BuildTimes rev = MitoModel.Build(LookFixtures.Data, () => back -= 1.0).Times;
            Assert.True(rev.ShapeMs >= 0.0 && rev.TotalMs >= 0.0 && rev.MsPerPass >= 0.0, "a clock that goes backwards gives no negative time");
        }

        /// <summary>AC-5: the log line has the stated form, in the invariant culture with one decimal.</summary>
        [Test]
        public static void DescribeFormat()
        {
            const string want = "Cytocoon: mitochondrion model built in 123.5 ms (48 shaping passes, 100.0 ms, 2.1 ms per pass)";
            Assert.Equal(want, new BuildTimes(48, 100.0, 123.45).Describe(), "the log line");
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(want, new BuildTimes(48, 100.0, 123.45).Describe(), "the log line under a decimal-comma culture");
            }
            catch (CultureNotFoundException)
            {
                // the host runs with invariant globalization; a custom decimal-comma culture stands in
                var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                CultureInfo.CurrentCulture = comma;
                Assert.Equal(want, new BuildTimes(48, 100.0, 123.45).Describe(), "the log line under a decimal-comma culture");
            }
            finally { CultureInfo.CurrentCulture = before; }
            Assert.Equal("Cytocoon: mitochondrion model built in 0.0 ms (0 shaping passes, 0.0 ms, 0.0 ms per pass)",
                         new BuildTimes(0, 0.0, 0.0).Describe(), "no passes and no clock");
        }

        /// <summary>AC-6: one MitoLook builds the model once; the per-instance path never builds it.</summary>
        [Test]
        public static void PlacementNeverBuilds()
        {
            MitoData d = LookFixtures.Data;
            int before = MitoModel.Builds;
            var look = new MitoLook(d);
            Assert.Equal(before + 1, MitoModel.Builds, "making one MitoLook builds the model exactly once");
            int after = MitoModel.Builds;
            MitoModel.BuildBean(d);
            Assert.Equal(after, MitoModel.Builds, "BuildBean leaves the count alone");
            MitoProjection projection = look.Model.Projection;
            for (int id = 1; id <= 100; id++)
            {
                InstancePose pose = MitoLook.Pose(d, id, id * 0.5, id * 0.1f, 0.02f, -id * 0.1f);
                MitoLook.Glow(d, id * 0.5, id);
                MitoLook.Phase(d, id);
                float[] u, v;
                projection.UvPlanes(out u, out v);
                projection.PaintPx(pose.ToWorld(look.Model.Centre), pose);
            }
            Assert.Equal(after, MitoModel.Builds, "100 placements build no model");
            Program.PlaceInstances(look, 100);
            Assert.Equal(after, MitoModel.Builds, "Program.PlaceInstances (the look-time path) builds no model");
        }

        static double ClockMs() { return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; }

        /// <summary>AC-7: the build fits the 500 ms ceiling and one placement takes at most 1 ms (medians of 5).</summary>
        [Test]
        public static void BuildFitsTheCeiling()
        {
            MitoData d = LookFixtures.Data;
            var total = new List<double>();
            var place = new List<double>();
            for (int i = 0; i < 5; i++)
            {
                var look = new MitoLook(d, ClockMs);
                total.Add(look.Model.Times.TotalMs);
                double s0 = ClockMs();
                Program.PlaceInstances(look, 100);
                place.Add((ClockMs() - s0) / 100.0);
            }
            double build = Program.Median(total), one = Program.Median(place);
            Console.WriteLine("     look build median " + build.ToString("0.0", CultureInfo.InvariantCulture) + " ms, placement median "
                              + one.ToString("0.0000", CultureInfo.InvariantCulture) + " ms");
            Assert.True(build <= 500.0, "the median build " + build + " ms is at most 500 ms");
            Assert.True(one <= 1.0, "the median placement " + one + " ms is at most 1 ms");
        }

        /// <summary>AC-8: the function behind `look-time` reports every key, and refuses 0 and 51 runs.</summary>
        [Test]
        public static void LookTimeJson()
        {
            using (JsonDocument doc = JsonDocument.Parse(Program.LookTime(TestRunner.Root, 2)))
            {
                JsonElement r = doc.RootElement;
                foreach (string k in new[] { "passes", "runs", "buildMsMedian", "buildMsMax", "shapeMsMedian", "msPerPassMedian", "placeMsMedian", "builds" })
                {
                    JsonElement v;
                    Assert.True(r.TryGetProperty(k, out v), "the JSON has " + k);
                    Assert.True(v.GetDouble() >= 0.0, k + " is not negative");
                }
                Assert.Equal(48, r.GetProperty("passes").GetInt32(), "passes");
                Assert.Equal(2, r.GetProperty("runs").GetInt32(), "runs");
                Assert.Equal(2, r.GetProperty("builds").GetInt32(), "builds");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => Program.LookTime(TestRunner.Root, 0), "0 runs");
            Assert.Throws<ArgumentOutOfRangeException>(() => Program.LookTime(TestRunner.Root, 51), "51 runs");
        }
    }
}
