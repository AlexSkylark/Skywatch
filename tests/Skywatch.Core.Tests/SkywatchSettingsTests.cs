using System.Collections.Generic;
using Skywatch.Core.Observation;
using Skywatch.Core.Settings;
using Xunit;

namespace Skywatch.Core.Tests
{
    /// <summary>Spec v0.1-survey-surroundings, test 15, plus the capability change.</summary>
    public class SkywatchSettingsTests
    {
        private static KeyValuePair<string, string> P(string key, string value) =>
            new KeyValuePair<string, string>(key, value);

        [Fact]
        public void Defaults_match_the_roadmap_table()
        {
            var s = SkywatchSettings.Defaults;
            Assert.Equal(1, s.Level(1).Reach);
            Assert.Equal(6, s.Level(2).Reach);
            Assert.Equal(13, s.Level(3).Reach);
            Assert.Equal(new[] { 1, 2, 3 }, new[] { s.Level(1).Capacity, s.Level(2).Capacity, s.Level(3).Capacity });
            Assert.Equal(new[] { 1.0, 1.5, 2.0 }, new[] { s.Level(1).Speed, s.Level(2).Speed, s.Level(3).Speed });
            Assert.Equal(new[] { 1000.0, 1500.0, 2000.0 },
                new[] { s.Level(1).SurveyCost, s.Level(2).SurveyCost, s.Level(3).SurveyCost });
            Assert.Equal(4, s.SurveyBaseDays);
            Assert.Equal(15, s.ScienceBase);
            Assert.Equal(3, s.ReputationBase);
            Assert.Equal(0.1 + 0.3 + 0.6, s.ShareResolved + s.ShareSurveyed + s.ShareCharacterized, 9);
        }

        [Fact]
        public void Missing_values_keep_their_defaults_without_warnings()
        {
            var warnings = new List<string>();
            var s = SkywatchSettings.Load(new[] { P("scienceBase", "20") }, warnings);

            Assert.Empty(warnings);
            Assert.Equal(20, s.ScienceBase);
            Assert.Equal(3, s.ReputationBase);
        }

        [Fact]
        public void Numbers_use_the_invariant_culture()
        {
            var s = SkywatchSettings.Load(new[] { P("scienceBase", "1.75") }, new List<string>());
            Assert.Equal(1.75, s.ScienceBase);
        }

        [Theory]
        [InlineData("toolbarButton", "never")]
        [InlineData("shareResolved", "1.2")]
        [InlineData("chanceCap", "abc")]
        [InlineData("surveyBaseDays", "NaN")]
        [InlineData("theta0Arcseconds", "0")]
        public void Invalid_values_fall_back_to_the_default_with_a_warning(string key, string value)
        {
            var warnings = new List<string>();
            var s = SkywatchSettings.Load(new[] { P(key, value) }, warnings);
            var defaults = SkywatchSettings.Defaults;

            Assert.Single(warnings);
            Assert.Contains(key, warnings[0]);
            Assert.Equal(defaults.ToolbarButton, s.ToolbarButton);
            Assert.Equal(defaults.ShareResolved, s.ShareResolved);
            Assert.Equal(defaults.ChanceCap, s.ChanceCap);
        }

        [Fact]
        public void Unknown_keys_are_reported()
        {
            var warnings = new List<string>();
            SkywatchSettings.Load(new[] { P("levl1Reach", "3") }, warnings);
            Assert.Contains(warnings, w => w.Contains("levl1Reach"));
        }

        [Theory]
        [InlineData("buildingOffsetX", "-255")]
        [InlineData("buildingOffsetY", "-312")]
        [InlineData("buildingRotation", "0")]
        public void The_building_spot_is_no_longer_a_setting(string key, string value)
        {
            var warnings = new List<string>();
            SkywatchSettings.Load(new[] { P(key, value) }, warnings);
            Assert.Equal($"Unknown setting '{key}' ignored.", Assert.Single(warnings));
        }

        [Fact]
        public void Out_of_range_levels_are_clamped()
        {
            var s = SkywatchSettings.Defaults;
            Assert.Same(s.Level(1), s.Level(0));
            Assert.Same(s.Level(3), s.Level(7));
        }

        [Fact]
        public void Capability_rejects_impossible_values()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new ObservationCapability(1, 0, 1, ObservationTypes.WideFieldSurvey));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new ObservationCapability(1, 1, 0, ObservationTypes.WideFieldSurvey));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new ObservationCapability(double.NaN, 1, 1, ObservationTypes.WideFieldSurvey));
            var ok = new ObservationCapability(-3, 2, 3, ObservationTypes.WideFieldSurvey);
            Assert.Equal(-3, ok.Reach);
            Assert.True(ok.Supports(ObservationTypes.WideFieldSurvey));
        }
    }
}
