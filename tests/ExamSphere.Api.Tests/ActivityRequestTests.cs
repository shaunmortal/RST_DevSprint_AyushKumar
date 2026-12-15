using System.ComponentModel.DataAnnotations;
using System.Reflection;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests;

public class ActivityRequestTests
{
    /// <summary>
    /// Validates an event type as MVC does for a record: with the attributes on its constructor parameter, which
    /// Validator.TryValidateObject would not see.
    /// </summary>
    private static bool IsValidEventType(ActivityType? eventType)
    {
        var parameter = typeof(ActivityRequest)
            .GetConstructors()
            .Single()
            .GetParameters()
            .Single(p => p.Name == nameof(ActivityRequest.EventType));
        var request = new ActivityRequest(eventType, null, null, null, null);
        var context = new ValidationContext(request) { MemberName = nameof(ActivityRequest.EventType) };

        return Validator.TryValidateValue(eventType, context, null, parameter.GetCustomAttributes<ValidationAttribute>());
    }

    [Fact]
    public void EventType_AcceptsEveryActivityType()
    {
        var types = Enum.GetValues<ActivityType>();

        Assert.All(types, type => Assert.True(IsValidEventType(type)));
    }

    [Theory]
    [InlineData(99)] // {"eventType": 99}
    [InlineData(29)] // {"eventType": "PhoneDetected, ExaminerEndedAttempt"}, the two values OR-ed together
    public void EventType_RejectsValuesThatAreNoActivityType(int value)
    {
        var valid = IsValidEventType((ActivityType)value);

        Assert.False(valid);
    }

    [Fact]
    public void EventType_IsRequired()
    {
        var valid = IsValidEventType(null);

        Assert.False(valid);
    }
}
