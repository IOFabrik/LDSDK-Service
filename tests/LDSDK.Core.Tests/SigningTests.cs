using System.Text.Json;
using LDSDK.Core;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Xunit;

namespace LDSDK.Core.Tests;

public sealed class SigningTests
{
    // Public RFC 8032 vector 1. Product helper builds reject this credential.
    public const string Seed = "9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60";
    public static ManifestSigner Signer() => new(Convert.FromHexString(Seed));

    [Fact]
    public void SharedGoVectorAndDeterministicSignatures()
    {
        var manifest = JsonSerializer.Deserialize<SignedManifest>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "signed-manifest.json")), Protocol.Json)!;
        var expected = Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "signed-manifest.hex")).Trim());
        Assert.Equal(expected, ManifestSigner.SigningBytes(manifest));
        var source = new FileDigest(manifest.Source.Sha256, manifest.Source.SizeBytes);
        var signed = Signer().Sign(source, manifest.Files);
        // The reference vector fixes a generator version. A new helper release
        // signs the same canonical fields with its own version.
        var referenceVersion = signed.Generator with { HelperVersion = manifest.Generator.HelperVersion };
        Assert.Equal(expected, ManifestSigner.SigningBytes(signed with { Generator = referenceVersion }));
        Assert.Equal(Protocol.HelperVersion, signed.Generator.HelperVersion);
        Assert.Equal(signed.Signature, Signer().Sign(source, manifest.Files).Signature);
        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PrivateKeyParameters(Convert.FromHexString(Seed)).GeneratePublicKey());
        verifier.BlockUpdate(expected, 0, expected.Length);
        Assert.True(verifier.VerifySignature(Convert.FromBase64String(manifest.Signature.Value)));
        var actual = ManifestSigner.SigningBytes(signed);
        verifier.BlockUpdate(actual, 0, actual.Length);
        Assert.True(verifier.VerifySignature(Convert.FromBase64String(signed.Signature.Value)));
    }

    [Fact]
    public void LocatorIsExcludedButContentAndMetadataAreBound()
    {
        var manifest = JsonSerializer.Deserialize<SignedManifest>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "signed-manifest.json")), Protocol.Json)!;
        var original = ManifestSigner.SigningBytes(manifest);
        Assert.Equal(original, ManifestSigner.SigningBytes(manifest with { Source = manifest.Source with { Path = "moved/Other.ACD" } }));
        Assert.NotEqual(original, ManifestSigner.SigningBytes(manifest with { Source = manifest.Source with { SizeBytes = 100 } }));
        Assert.NotEqual(original, ManifestSigner.SigningBytes(manifest with { Generator = manifest.Generator with { HelperVersion = "different" } }));
    }
}
