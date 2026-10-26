FROM eclipse-temurin:21-jdk AS build
WORKDIR /workspace
COPY .mvn .mvn
COPY mvnw pom.xml ./
RUN chmod +x mvnw
COPY src src
RUN ./mvnw -B -ntp package

FROM eclipse-temurin:21-jre
WORKDIR /app
RUN groupadd --system nodyssey && useradd --system --gid nodyssey --home-dir /app nodyssey
COPY --from=build --chown=nodyssey:nodyssey /workspace/target/backend-0.0.1-SNAPSHOT.jar app.jar
USER nodyssey
EXPOSE 8080
ENV SERVER_ADDRESS=0.0.0.0
ENTRYPOINT ["java", "-jar", "/app/app.jar"]
