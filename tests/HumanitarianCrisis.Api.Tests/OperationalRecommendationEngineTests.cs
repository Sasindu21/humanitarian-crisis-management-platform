using HumanitarianCrisis.Api.Operations;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class OperationalRecommendationEngineTests
{
    private static readonly OperationalRecommendationEngine.LocationContext Location = new(
        10, 4, "GN North", "උතුරු GN", "வடக்கு GN",
        "North District", "උතුරු දිස්ත්‍රික්කය", "வடக்கு மாவட்டம்", "North District");

    [Theory]
    [InlineData("Rescue", "ගොඩනැගිල්ලක සිරවී", "Critical", 100)]
    [InlineData("Water", "குடிநீர் இல்லை", "Medium", 40)]
    [InlineData("Food", "ආහාර නැත", "Medium", 40)]
    public void Localized_triage_signals_are_scored_and_flagged_for_human_verification(
        string requestType, string description, string expectedPriority, int expectedScore)
    {
        var assessment = TriageRules.Assess(requestType, description, 1);

        Assert.Equal(expectedPriority, assessment.Priority);
        Assert.Equal(expectedScore, assessment.Score);
        Assert.Equal("Needs verification", assessment.Confidence);
        Assert.Contains(assessment.Reasons, reason => reason.Contains("Localized Sinhala/Tamil keyword signal", StringComparison.Ordinal));
        Assert.Contains(assessment.Reasons, reason => reason.Contains("human verification", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("ගොඩනැගිල්ලක සිරවී නැත")]
    [InlineData("கட்டிடத்தில் சிக்கி இருக்கலாம்")]
    public void Localized_denial_or_uncertainty_does_not_add_life_threat_points(string description)
    {
        var assessment = TriageRules.Assess("Rescue", description, 1);

        Assert.Equal("High", assessment.Priority);
        Assert.Equal(45, assessment.Score);
        Assert.Equal("Needs verification", assessment.Confidence);
        Assert.DoesNotContain(assessment.Reasons,
            reason => reason.Contains("keyword signal for Immediate threat", StringComparison.Ordinal));
    }

    [Fact]
    public void Resource_matching_uses_type_unit_quantity_and_locality_and_explains_partial_stock()
    {
        var candidates = new[]
        {
            new OperationalRecommendationEngine.ResourceCandidate(
                1, "FOOD", "Food packs", "ආහාර", "உணவு", "packs", 3, "North District depot",
                new(10, 4, "GN North", "උතුරු GN", "வடக்கு GN",
                    "North District", "උතුරු දිස්ත්‍රික්කය", "வடக்கு மாவட்டம்")),
            new OperationalRecommendationEngine.ResourceCandidate(
                2, "MEDICINE", "Medical kits", "ඖෂධ", "மருந்து", "packs", 100, "North District depot",
                new(10, 4, "GN North", "උතුරු GN", "வடக்கு GN",
                    "North District", "උතුරු දිස්ත්‍රික්කය", "வடக்கு மாவட்டம்")),
            new OperationalRecommendationEngine.ResourceCandidate(
                3, "FOOD", "Food packs", "ආහාර", "உணவு", "boxes", 100, "North District depot",
                new(10, 4, "GN North", "උතුරු GN", "வடக்கு GN",
                    "North District", "උතුරු දිස්ත්‍රික්කය", "வடக்கு மாவட்டம்"))
        };

        var matches = OperationalRecommendationEngine.MatchResources("Food", "packs", 5, Location, candidates);

        var match = Assert.Single(matches);
        Assert.Equal(1, match.Id);
        Assert.Equal(3, match.SuggestedQuantity);
        Assert.Contains(match.Reasons, reason => reason.Contains("covers 3 of the remaining 5", StringComparison.Ordinal));
        Assert.Contains(match.Reasons, reason => reason.Contains("Same GN division", StringComparison.Ordinal));
    }

    [Fact]
    public void Shelter_matches_rank_capacity_location_and_recorded_suitability()
    {
        var candidates = new[]
        {
            new OperationalRecommendationEngine.ShelterCandidate(
                1, "Local shelter", "North District", "Local road", "Wheelchair access and medical support",
                30, 5, new(null, null, null, null, null, "North District", null, null)),
            new OperationalRecommendationEngine.ShelterCandidate(
                2, "Remote shelter", "South District", "Remote road", "Basic facilities",
                30, 5, new(null, null, null, null, null, "South District", null, null))
        };

        var matches = OperationalRecommendationEngine.MatchShelters(
            "Shelter", "Wheelchair access and medical support needed.", 8, Location, candidates);

        Assert.Equal(2, matches.Length);
        Assert.Equal(1, matches[0].Id);
        Assert.Contains(matches[0].Reasons, reason => reason.Contains("wheelchair access, medical support", StringComparison.Ordinal));
        Assert.Contains(matches[1].Reasons, reason => reason.Contains("unconfirmed", StringComparison.Ordinal));
    }

    [Fact]
    public void Volunteer_matches_exclude_unavailable_or_unverified_profiles_and_rank_relevant_skills()
    {
        var candidates = new[]
        {
            new OperationalRecommendationEngine.VolunteerCandidate(
                1, "Local volunteer", "Nurse, first aid", "North District", true, true,
                new(null, null, null, null, null, "North District", null, null)),
            new OperationalRecommendationEngine.VolunteerCandidate(
                2, "Unavailable volunteer", "Doctor", "North District", false, true,
                new(null, null, null, null, null, "North District", null, null)),
            new OperationalRecommendationEngine.VolunteerCandidate(
                3, "Unverified volunteer", "Nurse", "North District", true, false,
                new(null, null, null, null, null, "North District", null, null)),
            new OperationalRecommendationEngine.VolunteerCandidate(
                4, "Remote volunteer", "Medical doctor", "South District", true, true,
                new(null, null, null, null, null, "South District", null, null))
        };

        var matches = OperationalRecommendationEngine.MatchVolunteers("Medicine", Location, candidates);

        Assert.Equal(new[] { 1, 4 }, matches.Select(candidate => candidate.Id));
        Assert.Contains(matches[0].Reasons, reason => reason.Contains("verified and marked available", StringComparison.Ordinal));
        Assert.Contains(matches[0].Reasons, reason => reason.Contains("Reported locality matches", StringComparison.Ordinal));
    }
}
