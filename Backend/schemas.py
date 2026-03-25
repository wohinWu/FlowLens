from pydantic import BaseModel, HttpUrl


class StartSessionRequest(BaseModel):
    url: HttpUrl
