import io
import os
import shutil

from PIL import Image

import pictures
from tests.folders import FolderCase, write


def picture(width, height, format="PNG", mode="RGB", colour="red"):
    out = io.BytesIO()
    Image.new(mode, (width, height), colour).save(out, format)
    return out.getvalue()


def size_of(path):
    with Image.open(path) as image:
        return image.format, image.size


class WhatIsTaken(FolderCase):
    def build(self, *parts):
        return os.path.join(self.sample, "build", *parts)

    def test_a_portrait_is_kept_as_uploaded_and_made_1024_square(self):
        data = picture(1500, 1500)
        pictures.store(self.sample, pictures.CAST, "pat", data)
        with open(os.path.join(self.sample, "art", "cast", "pat.png"), "rb") as f:
            self.assertEqual(f.read(), data)
        self.assertEqual(size_of(self.build("cast", "pat.jpg")), ("JPEG", (1024, 1024)))

    def test_a_line_picture_goes_to_media(self):
        pictures.store(self.sample, pictures.LINES, "a" * 32, picture(1024, 1024, "WEBP"))
        self.assertTrue(os.path.isfile(os.path.join(self.sample, "art", "lines", "a" * 32 + ".webp")))
        self.assertEqual(size_of(self.build("media", "a" * 32 + ".jpg")), ("JPEG", (1024, 1024)))

    def test_a_jpeg_and_a_picture_with_transparency_are_taken(self):
        pictures.store(self.sample, pictures.CAST, "pat", picture(1024, 1024, "JPEG"))
        self.assertTrue(os.path.isfile(os.path.join(self.sample, "art", "cast", "pat.jpg")))
        pictures.store(self.sample, pictures.CAST, "kit", picture(1024, 1024, "PNG", "RGBA", (255, 0, 0, 0)))
        with Image.open(self.build("cast", "kit.jpg")) as image:
            self.assertGreater(image.getpixel((5, 5))[1], 240)

    def test_a_cover_two_wide_to_three_high_is_taken_whole(self):
        pictures.store(self.sample, pictures.COVER, "", picture(1024, 1536))
        self.assertEqual(size_of(self.build("cover.jpg")), ("JPEG", (1024, 1536)))
        self.assertTrue(os.path.isfile(os.path.join(self.sample, "art", "cover.png")))

    def test_a_cover_over_2048_high_is_made_smaller_in_the_same_shape(self):
        pictures.store(self.sample, pictures.COVER, "", picture(2000, 3000))
        self.assertEqual(size_of(self.build("cover.jpg")), ("JPEG", (1365, 2048)))
        with Image.open(os.path.join(self.sample, "art", "cover.png")) as image:
            self.assertEqual(image.size, (2000, 3000))

    def test_a_cover_is_two_to_three_to_the_nearest_pixel(self):
        pictures.store(self.sample, pictures.COVER, "", picture(1025, 1538))
        pictures.store(self.sample, pictures.COVER, "", picture(1025, 1537))
        with self.assertRaises(pictures.Refused):
            pictures.store(self.sample, pictures.COVER, "", picture(1025, 1536))


class WhatIsRefused(FolderCase):
    def refused(self, kind, data):
        with self.assertRaises(pictures.Refused) as caught:
            pictures.store(self.sample, kind, "pat", data)
        self.assertFalse(os.path.exists(os.path.join(self.sample, "art")))
        self.assertFalse(os.path.exists(os.path.join(self.sample, "build")))
        return str(caught.exception)

    def test_a_portrait_that_is_not_square_or_is_small_says_its_size(self):
        self.assertIn("1200 by 1024 pixels", self.refused(pictures.CAST, picture(1200, 1024)))
        self.assertIn("1023 by 1023 pixels", self.refused(pictures.LINES, picture(1023, 1023)))

    def test_a_cover_of_another_shape_or_size_says_its_size(self):
        self.assertIn("1500 by 1500 pixels", self.refused(pictures.COVER, picture(1500, 1500)))
        self.assertIn("1000 by 1500 pixels", self.refused(pictures.COVER, picture(1000, 1500)))
        self.assertIn("1536 by 1024 pixels", self.refused(pictures.COVER, picture(1536, 1024)))

    def test_a_file_that_is_not_a_picture_of_those_kinds_is_refused(self):
        self.refused(pictures.CAST, b"not a picture")
        self.refused(pictures.CAST, picture(1024, 1024, "GIF", "P"))
        self.refused(pictures.CAST, picture(1024, 1024, "BMP"))


class ReplacingAPicture(FolderCase):
    def test_moves_the_earlier_file_to_replaced(self):
        first, second = picture(1024, 1024, colour="red"), picture(1024, 1024, "JPEG", colour="blue")
        pictures.store(self.sample, pictures.CAST, "pat", first)
        pictures.store(self.sample, pictures.CAST, "pat", second)
        self.assertEqual(os.listdir(os.path.join(self.sample, "art", "cast")), ["pat.jpg"])
        (moved,) = os.listdir(os.path.join(self.sample, "art", "replaced"))
        self.assertTrue(moved.startswith("cast-pat-") and moved.endswith(".png"), moved)
        with open(os.path.join(self.sample, "art", "replaced", moved), "rb") as f:
            self.assertEqual(f.read(), first)

    def test_twice_in_a_second_keeps_every_earlier_file(self):
        for colour in ("red", "green", "blue"):
            pictures.store(self.sample, pictures.COVER, "", picture(1024, 1536, colour=colour))
        self.assertEqual(len(os.listdir(os.path.join(self.sample, "art", "replaced"))), 2)

    def test_a_refused_picture_leaves_the_one_there(self):
        first = picture(1024, 1024)
        pictures.store(self.sample, pictures.CAST, "pat", first)
        with self.assertRaises(pictures.Refused):
            pictures.store(self.sample, pictures.CAST, "pat", picture(900, 900))
        with open(os.path.join(self.sample, "art", "cast", "pat.png"), "rb") as f:
            self.assertEqual(f.read(), first)
        self.assertFalse(os.path.exists(os.path.join(self.sample, "art", "replaced")))


class WhenBuildIsDeleted(FolderCase):
    def test_the_jpegs_are_made_again_from_art(self):
        pictures.store(self.sample, pictures.COVER, "", picture(1024, 1536))
        pictures.store(self.sample, pictures.CAST, "pat", picture(1024, 1024))
        pictures.store(self.sample, pictures.LINES, "b" * 32, picture(2048, 2048))
        shutil.rmtree(os.path.join(self.sample, "build"))
        pictures.restore(self.sample)
        built = sorted(os.path.relpath(os.path.join(folder, name), self.sample).replace(os.sep, "/")
                       for folder, _, names in os.walk(os.path.join(self.sample, "build")) for name in names)
        self.assertEqual(built, ["build/cast/pat.jpg", "build/cover.jpg", "build/media/" + "b" * 32 + ".jpg"])

    def test_a_file_that_cannot_be_used_is_left_out(self):
        write(self.sample, "art/cast/pat.png", "not a picture")
        pictures.restore(self.sample)
        self.assertFalse(os.path.exists(os.path.join(self.sample, "build", "cast", "pat.jpg")))
