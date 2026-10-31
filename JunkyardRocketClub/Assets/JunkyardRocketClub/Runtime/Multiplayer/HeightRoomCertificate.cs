using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
namespace JunkyardRocketClub.Multiplayer
{
    // Unity Mono lacks CertificateRequest. BC only creates the ephemeral certificate;
    // the platform's SslStream remains responsible for all TLS traffic.
    internal static class HeightRoomCertificate
    {
        internal static X509Certificate2 Create()
        {
            var random=new SecureRandom();var keys=new RsaKeyPairGenerator();
            keys.Init(new KeyGenerationParameters(random,2048));var pair=keys.GenerateKeyPair();
            var generator=new X509V3CertificateGenerator();var name=new X509Name("CN=JRC Friend Room");
            generator.SetSerialNumber(new BigInteger(128,random).Add(BigInteger.One));
            generator.SetIssuerDN(name);generator.SetSubjectDN(name);generator.SetPublicKey(pair.Public);
            generator.SetNotBefore(DateTime.UtcNow.AddMinutes(-5));generator.SetNotAfter(DateTime.UtcNow.AddDays(1));
            generator.AddExtension(X509Extensions.BasicConstraints,true,new BasicConstraints(false));
            generator.AddExtension(X509Extensions.KeyUsage,true,new KeyUsage(KeyUsage.DigitalSignature|KeyUsage.KeyEncipherment));
            generator.AddExtension(X509Extensions.ExtendedKeyUsage,false,new ExtendedKeyUsage(KeyPurposeID.id_kp_serverAuth));
            var certificate=generator.Generate(new Asn1SignatureFactory("SHA256WITHRSA",pair.Private,random));
            var store=new Pkcs12StoreBuilder().SetKeyAlgorithm(Org.BouncyCastle.Asn1.Pkcs.PkcsObjectIdentifiers.PbeWithShaAnd3KeyTripleDesCbc).SetCertAlgorithm(Org.BouncyCastle.Asn1.Pkcs.PkcsObjectIdentifiers.PbeWithShaAnd3KeyTripleDesCbc).SetUseDerEncoding(true).Build();
            store.SetKeyEntry("room",new AsymmetricKeyEntry(pair.Private),new[]{new X509CertificateEntry(certificate)});
            var password=Guid.NewGuid().ToString("N");using(var memory=new MemoryStream())
            {
                store.Save(memory,password.ToCharArray(),random);var bytes=memory.ToArray();
                try{return new X509Certificate2(bytes,password,X509KeyStorageFlags.Exportable);}
                finally{Array.Clear(bytes,0,bytes.Length);}
            }
        }
    }
}
