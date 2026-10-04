FROM node:24-alpine AS build
WORKDIR /src

# The image build only needs to compile the app. Playwright would otherwise
# pull a browser into it that nothing here runs.
ENV PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# The footer names the commit it was built from. There is no .git in this
# context, so it comes in from outside; a local build is a dev build.
ARG APP_COMMIT=dev
RUN npm run build

FROM nginx:1.29-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist /usr/share/nginx/html
EXPOSE 80
