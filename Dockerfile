FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/SharedKernel/ src/SharedKernel/
COPY src/Services/ src/Services/

RUN dotnet restore src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Presentation/UniTask.ApplicationFulfillment.Presentation.csproj \
    && dotnet restore src/Services/TaskManagement/UniTask.TaskManagement.Presentation/UniTask.TaskManagement.Presentation.csproj \
    && dotnet restore src/Services/UserIdentity/UniTask.UserIdentity.Presentation/UniTask.UserIdentity.Presentation.csproj

RUN dotnet publish src/Services/ApplicationFulfillment/UniTask.ApplicationFulfillment.Presentation/UniTask.ApplicationFulfillment.Presentation.csproj \
    --configuration Release --no-restore --output /out/application-fulfillment \
    && dotnet publish src/Services/TaskManagement/UniTask.TaskManagement.Presentation/UniTask.TaskManagement.Presentation.csproj \
    --configuration Release --no-restore --output /out/task-management \
    && dotnet publish src/Services/UserIdentity/UniTask.UserIdentity.Presentation/UniTask.UserIdentity.Presentation.csproj \
    --configuration Release --no-restore --output /out/user-identity

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS application-fulfillment
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
COPY --from=build --chown=$APP_UID:$APP_UID /out/application-fulfillment ./
ENTRYPOINT ["dotnet", "UniTask.ApplicationFulfillment.Presentation.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS task-management
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
COPY --from=build --chown=$APP_UID:$APP_UID /out/task-management ./
ENTRYPOINT ["dotnet", "UniTask.TaskManagement.Presentation.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS user-identity
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
COPY --from=build --chown=$APP_UID:$APP_UID /out/user-identity ./
ENTRYPOINT ["dotnet", "UniTask.UserIdentity.Presentation.dll"]
