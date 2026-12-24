1.Clone repostory https://github.com/Lourensen2340/Task4-C-.git

2. Go to path cd Task4-C-

3.build container docker build -t task4 -f Task_4/Dockerfile .

4. Run container docker run -d \
  --name task4 \
  --restart unless-stopped \
  -p 127.0.0.1:8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ASPNETCORE_URLS=http://+:8080 \
  task4
