using System.Text.Json;

using ExamSphere.Api.Dtos;

namespace ExamSphere.Api.Tests;

/// <summary>Reads save request items the way the API does, to pin down "left out" versus "null".</summary>
public class AnswerItemTests
{
    [Fact]
    public void SelectedOption_SetsTheAnswerAndKeepsTheMark()
    {
        var item = Read("""{ "questionId": 7, "selectedOptionId": 12 }""");

        Assert.True(item.ChangesAnswer);
        Assert.Equal(12, item.SelectedOptionId);
        Assert.Null(item.MarkedForReview);
    }

    [Fact]
    public void NullSelectedOption_ClearsTheAnswer()
    {
        var item = Read("""{ "questionId": 7, "selectedOptionId": null, "markedForReview": false }""");

        Assert.True(item.ChangesAnswer);
        Assert.Null(item.SelectedOptionId);
        Assert.False(item.MarkedForReview);
    }

    [Fact]
    public void MarkOnly_KeepsTheAnswer()
    {
        var item = Read("""{ "questionId": 7, "markedForReview": true }""");

        Assert.False(item.ChangesAnswer);
        Assert.True(item.MarkedForReview);
    }

    private static AnswerItem Read(string json) => JsonSerializer.Deserialize<AnswerItem>(json, JsonSerializerOptions.Web)!;
}
