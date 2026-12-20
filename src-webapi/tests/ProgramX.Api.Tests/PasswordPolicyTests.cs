using NUnit.Framework;
using ProgramX.Domain;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class PasswordPolicyTests
{
    [TestCase("ValidPass123!", true)]
    [TestCase("too-short!", false)]
    [TestCase("ALLUPPERCASE1!", false)]
    [TestCase("lowercaseonly1!", false)]
    [TestCase("NoDigitsHere!", false)]
    [TestCase("NoSymbolHere123", false)]
    public void IsValidAppliesAllStrengthRequirements(string password, bool expected)
    {
        Assert.That(PasswordPolicy.IsValid(password), Is.EqualTo(expected));
    }
}
