using System;
using System.Globalization;
using NUnit.Framework;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Culture des tests : la variable d'environnement SHONEN_TEST_CULTURE (ex. « fr-FR », comme les téléphones de Kevin)
    /// force la culture courante de toute la suite. La CI lance la suite une seconde fois en fr-FR : un nombre formaté ou
    /// lu avec la culture courante (virgule décimale) y casse un test.
    /// </summary>
    [SetUpFixture]
    public class CultureSetup
    {
        public const string Variable = "SHONEN_TEST_CULTURE";

        public static string Requested => Environment.GetEnvironmentVariable(Variable);

        [OneTimeSetUp]
        public void Apply()
        {
            string name = Requested;
            if (string.IsNullOrEmpty(name)) return;
            var culture = CultureInfo.GetCultureInfo(name);
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
    }

    public class CultureSetupTests
    {
        [Test]
        public void Requested_culture_is_in_effect()
        {
            string name = CultureSetup.Requested;
            if (string.IsNullOrEmpty(name)) Assert.Pass("culture par défaut de la machine");
            Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo(name));
            if (name.StartsWith("fr", StringComparison.Ordinal))
                Assert.That(1.5.ToString(CultureInfo.CurrentCulture), Is.EqualTo("1,5"), "virgule décimale active");
        }
    }
}
