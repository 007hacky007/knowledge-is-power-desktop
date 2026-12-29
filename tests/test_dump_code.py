import unittest

from pipeline import dump_code


class PatchTest(unittest.TestCase):
    SOURCE = "\n".join(old for old, _new in dump_code.FIXES)

    def test_fixes_are_applied_once(self):
        once = dump_code.patch(self.SOURCE)
        self.assertEqual(once.count("GroupBy"), 2)
        self.assertEqual(dump_code.patch(once), once)

    def test_changed_source_is_reported(self):
        with self.assertRaises(dump_code.DumpError):
            dump_code.patch("something else")


if __name__ == "__main__":
    unittest.main()
