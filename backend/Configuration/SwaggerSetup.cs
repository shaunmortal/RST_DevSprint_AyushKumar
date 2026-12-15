using Microsoft.OpenApi;

namespace ExamSphere.Api.Configuration;

public static class SwaggerSetup
{
    private const string BearerScheme = "Bearer";

    /// <summary>Swagger/OpenAPI docs with an "Authorize" button that accepts the JWT from /api/auth/login.</summary>
    public static IServiceCollection AddExamSphereSwagger(this IServiceCollection services) =>
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(
                "v1",
                new OpenApiInfo
                {
                    Title = "ExamSphere API",
                    Version = "v1",
                    Description = "Online Examination & Monitoring System (RST DevSprint).",
                }
            );
            options.AddSecurityDefinition(
                BearerScheme,
                new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Paste the token returned by POST /api/auth/login.",
                }
            );
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [],
            });

            var xmlDocs = Path.Combine(AppContext.BaseDirectory, "ExamSphere.Api.xml");
            if (File.Exists(xmlDocs))
            {
                options.IncludeXmlComments(xmlDocs);
            }
        });
}
