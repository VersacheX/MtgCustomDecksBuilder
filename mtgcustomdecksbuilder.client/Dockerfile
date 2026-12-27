# Use Nginx to serve static files
FROM nginx:alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY dist/mtgcustomdecksbuilder.client/browser/ /usr/share/nginx/html/
EXPOSE 80
