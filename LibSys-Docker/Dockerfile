FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY LibSysWeb.csproj ./
RUN dotnet restore LibSysWeb.csproj

COPY . .
RUN dotnet publish LibSysWeb.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV TZ=Europe/Kyiv

COPY --from=build /app/publish .

EXPOSE 8080

ENTRYPOINT ["dotnet", "LibSysWeb.dll"]
