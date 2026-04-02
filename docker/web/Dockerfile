# Build Angular app and serve with nginx (context: repository root = Scrumbly/)
FROM node:20-alpine AS build
WORKDIR /app

COPY Scrumbly.Web/package.json Scrumbly.Web/package-lock.json ./
RUN npm ci

COPY Scrumbly.Web/ ./
RUN npm run build -- --configuration production

FROM nginx:alpine
COPY docker/web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/scrumbly.web /usr/share/nginx/html

EXPOSE 80
