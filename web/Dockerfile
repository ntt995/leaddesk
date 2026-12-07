# LeadDesk web app: Angular production build served by nginx. Build context: web/
FROM node:22-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginx:alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist/leaddesk-web/browser /usr/share/nginx/html
EXPOSE 80
