# Build multi-stage del cliente (spec §10.5): Vite compila los estáticos y nginx los sirve con proxy a la Api.
FROM node:24-alpine AS build
WORKDIR /client
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Id de la cuenta de demo del seed: el cliente la ofrece sola al abrir.
ARG VITE_DEMO_ACCOUNT_ID=""
ENV VITE_DEMO_ACCOUNT_ID=$VITE_DEMO_ACCOUNT_ID
RUN npm run build

FROM nginx:1.29-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /client/dist /usr/share/nginx/html
EXPOSE 80
