FROM python:3.13-alpine
COPY check_page.py /check_page.py
COPY container/run.sh /run.sh
RUN chmod 755 /run.sh && adduser -D -H -u 10001 check
USER 10001
ENTRYPOINT ["/run.sh"]
