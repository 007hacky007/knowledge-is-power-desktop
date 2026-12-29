import unittest

from pipeline import texts


class EditLocTest(unittest.TestCase):
    def test_replaces_only_listed_keys(self):
        src = "String ID\tText\r\nA\tone\r\nConnectDevice\told\r\nB\tthree\r\n".encode("utf-16")
        out, found = texts.edit_loc(src, {"ConnectDevice": "new"})
        self.assertEqual(found, ["ConnectDevice"])
        self.assertEqual(out.decode("utf-16"), "String ID\tText\r\nA\tone\r\nConnectDevice\tnew\r\nB\tthree\r\n")
        self.assertTrue(out.startswith(b"\xff\xfe"))

    def test_rejects_other_encodings(self):
        with self.assertRaises(texts.TextError):
            texts.edit_loc(b"String ID\tText\r\n", {})

    def test_replacements_have_no_control_characters(self):
        for lang, values in texts.REPLACEMENTS.items():
            for key, v in values.items():
                self.assertFalse(any(c in v for c in "\t\r\n"), (lang, key))


if __name__ == "__main__":
    unittest.main()
