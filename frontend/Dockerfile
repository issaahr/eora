FROM node:22-alpine AS development

WORKDIR /app

COPY package*.json ./

RUN npm ci

COPY . .

EXPOSE 5173

CMD ["npm", "run", "dev", "--", "--host", "0.0.0.0"]

FROM development AS build
ARG VITE_API_URL=""
ARG VITE_DEMO_URL=""
RUN npm run build

FROM development AS private-build
RUN VITE_PRIVATE_ENTRY=true npm run build

FROM caddy:2-alpine AS private-local
COPY --from=private-build /app/dist /srv

FROM nginx:alpine AS production
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
