using Shouldly;
using Watchious.Authentication;
using Xunit;

namespace Watchious.Core.Tests;

// What Swift sends (Authentication.swift) becomes the app's account.
public sealed class AppleAccountAnswerTests
{
    [Fact]
    public void User_IsRead()
    {
        // Act
        var account = AppleAccountAnswer.Read(
            """
            {"credentialState":"NotFound","user":{"id":"001.abc","idToken":"e.y.J","authorizationCode":"c-1","state":"s-1","email":"sam@example.com",
             "name":"Sam Apple","givenName":"Sam","familyName":"Apple","realUserStatus":"LikelyReal"}}
            """).GetAccount();

        // Assert
        (account.UserId, account.IdToken, account.AuthorizationCode, account.State).ShouldBe(("001.abc", "e.y.J", "c-1", "s-1"));
        (account.Email, account.Name, account.GivenName, account.FamilyName).ShouldBe(("sam@example.com", "Sam Apple", "Sam", "Apple"));
        account.RealUserStatus.ShouldBe(AppleRealUserStatus.LikelyReal);
    }

    [Fact]
    public void User_OfALaterSignIn_HasNoName()
    {
        // Act
        var account = AppleAccountAnswer.Read("""{"credentialState":"NotFound","user":{"id":"001.abc","realUserStatus":"Unknown"}}""").GetAccount();

        // Assert
        account.UserId.ShouldBe("001.abc");
        (account.IdToken, account.AuthorizationCode, account.State, account.Email, account.Name).ShouldBe((null, null, null, null, null));
        account.RealUserStatus.ShouldBe(AppleRealUserStatus.Unknown);
    }

    [Theory]
    [InlineData("Authorized", AppleCredentialState.Authorized)]
    [InlineData("Revoked", AppleCredentialState.Revoked)]
    [InlineData("Transferred", AppleCredentialState.Transferred)]
    [InlineData("NotFound", AppleCredentialState.NotFound)]
    public void State_IsRead(string name, AppleCredentialState expected)
    {
        // Act
        var answer = AppleAccountAnswer.Read($$"""{"credentialState":"{{name}}"}""");

        // Assert
        answer.CredentialState.ShouldBe(expected);
    }

    [Fact]
    public void UsersNo_Cancels()
    {
        // Act
        Action act = () => AppleAccountAnswer.Read("""{"credentialState":"NotFound","error":1001,"message":"No"}""");

        // Assert
        act.ShouldThrow<TaskCanceledException>();
    }

    [Fact]
    public void Failure_HasApplesReason_AndWhatIsNeeded()
    {
        // Act
        Action act = () => AppleAccountAnswer.Read("""{"credentialState":"NotFound","error":1000,"message":"Apple's words"}""");

        // Assert
        var message = act.ShouldThrow<InvalidOperationException>().Message;
        message.ShouldContain("1000: Apple's words");
        message.ShouldContain("SignInWithApple");
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"credentialState":"Authorized"}""")]
    public void AnswerWithoutAUser_Throws(string json)
    {
        // Act
        Action act = () => AppleAccountAnswer.Read(json).GetAccount();

        // Assert
        act.ShouldThrow<InvalidOperationException>();
    }
}
