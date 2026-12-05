FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

COPY src/Assistant.Api/Assistant.Api.csproj src/Assistant.Api/
RUN dotnet restore src/Assistant.Api/Assistant.Api.csproj --runtime linux-arm64

COPY src/Assistant.Api/ src/Assistant.Api/
RUN dotnet publish src/Assistant.Api/Assistant.Api.csproj \
    --configuration Release \
    --runtime linux-arm64 \
    --self-contained false \
    --no-restore \
    -p:UseAppHost=false \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Assistant.Api.dll"]
