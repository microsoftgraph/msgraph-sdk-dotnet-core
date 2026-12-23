// ------------------------------------------------------------------------------
//  Copyright (c) Microsoft Corporation.  All Rights Reserved.  Licensed under the MIT License.  See License in the project root for license information.
// ------------------------------------------------------------------------------

namespace Microsoft.Graph.DotnetCore.Core.Test.Extensions
{
    using System.IdentityModel.Tokens.Jwt;
    using System.Security.Claims;
    using Microsoft.IdentityModel.Protocols.OpenIdConnect;
    using Microsoft.IdentityModel.Tokens;
    using Moq;
    using Xunit;

    public class ITokenValidableExtensionTests
    {
        private const string PublisherId = "0bf30f3b-4a52-48df-9a82-234910c4a086";
        private const string OtherPublisherId = "11111111-1111-1111-1111-111111111111";

        [Theory]
        [InlineData("1.0", PublisherId, null, true)]
        [InlineData("2.0", null, PublisherId, true)]
        [InlineData("1.0", "0BF30F3B-4A52-48DF-9A82-234910C4A086", null, true)]
        [InlineData("2.0", null, "0BF30F3B-4A52-48DF-9A82-234910C4A086", true)]
        [InlineData("1.0", OtherPublisherId, null, false)]
        [InlineData("2.0", null, OtherPublisherId, false)]
        [InlineData("1.0", null, null, false)]
        [InlineData("2.0", null, null, false)]
        [InlineData("1.0", null, PublisherId, false)]
        [InlineData("2.0", PublisherId, null, false)]
        [InlineData("1.0", OtherPublisherId, PublisherId, false)]
        [InlineData("2.0", PublisherId, OtherPublisherId, false)]
        [InlineData(null, PublisherId, PublisherId, false)]
        [InlineData("3.0", PublisherId, PublisherId, false)]
        public void IsTokenValidChecksVersionSpecificPublisher(string version, string appId, string authorizedParty, bool expected)
        {
            var payload = new JwtPayload();
            if (version != null)
                payload["ver"] = version;
            if (appId != null)
                payload["appid"] = appId;
            if (authorizedParty != null)
                payload["azp"] = authorizedParty;

            var handler = CreateHandler(new JwtSecurityToken(new JwtHeader(), payload));

            Assert.Equal(expected, ValidateToken(handler.Object));
            handler.Verify(x => x.ValidateToken(
                It.IsAny<string>(), It.IsAny<TokenValidationParameters>(), out It.Ref<SecurityToken>.IsAny), Times.Once);
        }

        [Theory]
        [InlineData("1.0", "appid")]
        [InlineData("2.0", "azp")]
        public void IsTokenValidRejectsMultiplePublishers(string version, string publisherClaim)
        {
            var payload = new JwtPayload
            {
                ["ver"] = version,
                [publisherClaim] = new[] { PublisherId, OtherPublisherId }
            };
            var handler = CreateHandler(new JwtSecurityToken(new JwtHeader(), payload));

            Assert.False(ValidateToken(handler.Object));
        }

        [Fact]
        public void IsTokenValidRejectsMissingValidatedToken()
        {
            var handler = CreateHandler(null);

            Assert.False(ValidateToken(handler.Object));
        }

        [Fact]
        public void IsTokenValidRejectsFailedTokenValidation()
        {
            var handler = new Mock<JwtSecurityTokenHandler>(MockBehavior.Strict);
            handler.Setup(x => x.ValidateToken(
                It.IsAny<string>(), It.IsAny<TokenValidationParameters>(), out It.Ref<SecurityToken>.IsAny))
                .Throws(new SecurityTokenValidationException());

            Assert.False(ValidateToken(handler.Object));
        }

        [Fact]
        public void IsTokenValidPreservesStandardValidation()
        {
            SecurityToken validatedToken = new JwtSecurityToken(new JwtHeader(), new JwtPayload
            {
                ["ver"] = "2.0",
                ["azp"] = PublisherId
            });
            TokenValidationParameters parameters = null;
            var handler = new Mock<JwtSecurityTokenHandler>(MockBehavior.Strict);
            handler.Setup(x => x.ValidateToken(It.IsAny<string>(),
                It.IsAny<TokenValidationParameters>(), out validatedToken))
                .Callback(new ValidateTokenCallback((string token, TokenValidationParameters validationParameters, out SecurityToken result) =>
                {
                    parameters = validationParameters;
                    result = validatedToken;
                }))
                .Returns(new ClaimsPrincipal());

            Assert.True(ValidateToken(handler.Object));
            Assert.True(parameters.ValidateIssuer);
            Assert.True(parameters.ValidateAudience);
            Assert.True(parameters.ValidateIssuerSigningKey);
            Assert.True(parameters.ValidateLifetime);
            Assert.Equal(new[] { "https://issuer.example/" }, parameters.ValidIssuers);
            Assert.Equal(new[] { "test-application" }, parameters.ValidAudiences);
        }

        private static Mock<JwtSecurityTokenHandler> CreateHandler(SecurityToken validatedToken)
        {
            var handler = new Mock<JwtSecurityTokenHandler>(MockBehavior.Strict);
            handler.Setup(x => x.ValidateToken(
                It.IsAny<string>(), It.IsAny<TokenValidationParameters>(), out validatedToken))
                .Returns(new ClaimsPrincipal());
            return handler;
        }

        private static bool ValidateToken(JwtSecurityTokenHandler handler)
        {
            return ITokenValidableExtension.IsTokenValid("validation-token", handler,
                new OpenIdConnectConfiguration(), new[] { "https://issuer.example/" }, new[] { "test-application" });
        }

        private delegate void ValidateTokenCallback(string token, TokenValidationParameters parameters, out SecurityToken validatedToken);
    }
}
