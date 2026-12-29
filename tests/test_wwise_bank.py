import tempfile
import unittest
from pathlib import Path

from pipeline import wwise_bank as wb


class NotInstalledTest(unittest.TestCase):
    def test_folder_of_filler_banks_is_a_language_the_dump_lacks(self):
        with tempfile.TemporaryDirectory() as d:
            self.assertFalse(wb.not_installed(Path(d)))
            (Path(d) / "a.bnk").write_bytes(b'{"Chunks": []}')
            self.assertTrue(wb.not_installed(Path(d)))
            (Path(d) / "b.bnk").write_bytes(b"BKHD")
            self.assertFalse(wb.not_installed(Path(d)))


if __name__ == "__main__":
    unittest.main()
