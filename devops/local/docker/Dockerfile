# syntax=docker/dockerfile:1.7
FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS publish
ARG PROJECT
WORKDIR /src
COPY dotnet/ ./dotnet/
# Compose can schedule all hosts together. Share one publish slot and cap MSBuild parallelism.
RUN --mount=type=cache,id=querify-nuget,target=/root/.nuget/packages,sharing=locked \
    DOTNET_PROCESSOR_COUNT=4 dotnet publish "dotnet/$PROJECT/$PROJECT.csproj" -c Release -o /out --no-self-contained -p:UseAppHost=true \
    && mv "/out/$PROJECT" /out/querify

FROM mcr.microsoft.com/dotnet/aspnet:11.0.1
RUN install -d -m 0700 -o "$APP_UID" -g app /var/lib/querify/keys
USER $APP_UID
WORKDIR /app
COPY --from=publish /out/ ./
ENTRYPOINT ["/app/querify"]
