#---------------------------------------------------------------------------------------------
#
#                       \ | /
#   —————————————————     ⩛  —
#       ————————————— ———————  —
#           —————————      ||
#   
#   MAGPORT LIBRARY: Monty (English comments)
#   magpass.py
#
#   MagPass v0.1
#   by June Sugg
#
#   Last updated on December 19, 2026
#
#---------------------------------------------------------------------------------------------

from dataclasses import dataclass
from enum import Enum

#---------------------------------------------------------------------------------------------

class Gender(Enum):
    FEMALE = 1
    MALE = 2
    OTHER = 3
    DONT_SPECIFY = 4
    CUSTOM = 5

class DateFormat(Enum):
    DMY = 1
    MDY = 2
    YMD = 3

#---------------------------------------------------------------------------------------------

# MagPass > Privacy Info
@dataclass
class PrivacyInfo:
    last_name: str
    first_name: str
    birth_date: str
    solar_birth_date: bool

    gender: Gender
    gender_custom: str

    region_country: str
    region_subdivision: str
    region_locality: str

# MagPass > Settings
@dataclass
class Settings:
    languages: bytearray
    date_format: DateFormat

#---------------------------------------------------------------------------------------------

# A MagPass skeleton
@dataclass
class MagPass:

    name: str
    avatar: bytes
    version: str
    length: int

    privacy: PrivacyInfo
    settings: Settings