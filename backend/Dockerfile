FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/Eora.Api.csproj", "./"]
RUN dotnet restore "Eora.Api.csproj"
COPY ["src/", "./"]
RUN dotnet publish "Eora.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Eora.Api.dll"]
