namespace EventApi.Extensions
{
    public static class WebApplicationExtensions
    {
        public static WebApplication UseOpenApiDocumentation(this WebApplication app)
        {
            app.MapOpenApi(); //вместо UseSwagger();

            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "Open Api v1");
                options.RoutePrefix = "swagger";
            });

            return app;
        }
    }
}
