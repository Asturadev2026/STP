FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/GenericBank.Api/GenericBank.Api.csproj src/GenericBank.Api/
RUN dotnet restore src/GenericBank.Api/GenericBank.Api.csproj

COPY src/GenericBank.Api/ src/GenericBank.Api/
COPY db/ db/
RUN dotnet publish src/GenericBank.Api/GenericBank.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Railway injects $PORT; Program.cs binds Kestrel to it when present.
ENV ASPNETCORE_ENVIRONMENT=Production
ENTRYPOINT ["dotnet", "GenericBank.Api.dll"]
