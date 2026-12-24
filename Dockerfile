# The React app
FROM node:26-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

# The API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /app
COPY global.json Directory.Build.props ./
COPY src/MeetPlanner.Core/MeetPlanner.Core.csproj src/MeetPlanner.Core/
COPY src/MeetPlanner.Api/MeetPlanner.Api.csproj src/MeetPlanner.Api/
RUN dotnet restore src/MeetPlanner.Api
COPY src/ src/
RUN dotnet publish src/MeetPlanner.Api -c Release --no-restore -o /out

# Only what is needed to run, as a non-root user
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /out ./
COPY --from=web /web/dist ./wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "MeetPlanner.Api.dll"]
