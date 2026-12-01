using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace DevTaskHubBackend.Helpers;

internal sealed class SaasOpenApiExamples : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            operation.Security = [];

        var path = context.ApiDescription.RelativePath?.Split('{')[0].TrimEnd('/');
        var examples = path switch
        {
            "api/Company/Register" => ("""
                {"companyName":"ABC Technologies","companyEmail":"info@abctech.example",
                "phoneNumber":"9876543210","adminFullName":"Rahul Sharma","adminEmail":"rahul@abctech.example","password":"ExamplePassword123!"}
                """, "201", """{"companyId":"01953850-b85b-776a-b0dd-4279e384e970","companyCode":"011126"}"""),
            "api/Company/Verify-Email" => ("""
                {"companyCode":"011126","token":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"}
                """, "204", null),
            "api/Company/Resend-Verification" => ("""
                {"companyCode":"011126","companyEmail":"info@abctech.example"}
                """, "202", null),
            "api/Auth/Login" => ("""
                {"companyCode":"011126","email":"rahul@abctech.example","password":"ExamplePassword123!"}
                """, "202", """
                {"requiresAuthenticator":true,"challengeToken":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA","expiresInSeconds":180}
                """),
            "api/Auth/Verify-Authenticator" => ("""
                {"companyCode":"011126","challengeToken":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA","authenticatorCode":"123456"}
                """, "200", """
                {"success":true,"message":"Login successful.","data":{"role":"Admin","token":"company-jwt","refreshToken":"opaque-refresh-token"}}
                """),
            "api/Auth/Refresh-Token" => ("""{"refreshToken":"opaque-refresh-token"}""", "200", """
                {"success":true,"data":{"role":"Admin","token":"new-company-jwt","refreshToken":"new-opaque-refresh-token"}}
                """),
            "api/PlatformAuth/Login" => ("""
                {"email":"owner@example.com","password":"ExampleOwnerPassword123!","authenticatorCode":"123456"}
                """, "200", """
                {"platformAdminId":"01953850-b85b-776a-b0dd-4279e384e971","fullName":"Platform Owner","token":"platform-jwt","expiresAt":"2026-11-30T10:15:00Z"}
                """),
            "api/Platform/Get-Companies" => (null, "200", """
                [{"companyId":"01953850-b85b-776a-b0dd-4279e384e970","companyName":"ABC Technologies","companyCode":"011126",
                "email":"info@abctech.example","isActive":true,"createdAt":"2026-11-30T10:00:00Z","employeeCount":1}]
                """),
            "api/Platform/Update-Company-Status" => ("""{"isActive":false}""", "204", null),
            "api/Company/Get-My-Company" => (null, "200", """
                {"companyId":"01953850-b85b-776a-b0dd-4279e384e970","companyName":"ABC Technologies","companyCode":"011126",
                "email":"info@abctech.example","phoneNumber":"9876543210","isActive":true}
                """),
            _ => default((string? Request, string? Status, string? Response))
        };

        if (examples.Item1 is { } request &&
            operation.RequestBody?.Content?.TryGetValue("application/json", out var requestMedia) == true)
            requestMedia.Example = JsonNode.Parse(request);

        if (examples.Item2 is { } status && examples.Item3 is { } body &&
            operation.Responses?.TryGetValue(status, out var response) == true && response is OpenApiResponse concrete)
        {
            concrete.Content ??= new Dictionary<string, OpenApiMediaType>();
            if (!concrete.Content.TryGetValue("application/json", out var responseMedia))
                concrete.Content["application/json"] = responseMedia = new OpenApiMediaType();
            responseMedia.Example = JsonNode.Parse(body);
        }
    }
}
