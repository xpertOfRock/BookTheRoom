import { useEffect, useMemo, useRef, useState } from "react";
import { Box, Flex, Icon, IconButton, Image, SimpleGrid, Text } from "@chakra-ui/react";
import { FaCloudUploadAlt, FaTimes } from "react-icons/fa";
import { useTranslation } from "react-i18next";

export const MAX_IMAGES = 20;

/**
 * Photo picker with previews: click or drag & drop. Shows current photos when editing.
 * The backend replaces ALL photos when new ones are uploaded, which the hint makes clear.
 */
function ImagePicker({ files, onChange, existing = [], isInvalid }) {
  const { t } = useTranslation();
  const input = useRef(null);
  const [dragging, setDragging] = useState(false);

  const previews = useMemo(() => files.map((f) => ({ file: f, url: URL.createObjectURL(f) })), [files]);
  useEffect(() => () => previews.forEach((p) => URL.revokeObjectURL(p.url)), [previews]);

  const add = (list) => {
    const images = Array.from(list).filter((f) => f.type.startsWith("image/"));
    onChange([...files, ...images].slice(0, MAX_IMAGES));
  };

  const showExisting = existing.length > 0 && files.length === 0;

  return (
    <Box>
      <Flex
        direction="column"
        align="center"
        justify="center"
        gap={1}
        p={5}
        borderWidth="2px"
        borderStyle="dashed"
        borderRadius="xl"
        borderColor={isInvalid ? "red.400" : dragging ? "brand.400" : "gray.200"}
        bg={dragging ? "brand.50" : "gray.50"}
        cursor="pointer"
        transition="all 0.15s"
        _hover={{ borderColor: "brand.300" }}
        onClick={() => input.current?.click()}
        onDragOver={(e) => {
          e.preventDefault();
          setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={(e) => {
          e.preventDefault();
          setDragging(false);
          add(e.dataTransfer.files);
        }}
        role="button"
        aria-label={t("images.upload")}
      >
        <Icon as={FaCloudUploadAlt} boxSize={8} color="brand.400" />
        <Text fontWeight="semibold">{t("images.drop")}</Text>
        <Text fontSize="xs" color="gray.500">
          {t("images.formats", { count: MAX_IMAGES })}
        </Text>
        <input
          ref={input}
          type="file"
          accept="image/*"
          multiple
          hidden
          onChange={(e) => {
            add(e.target.files);
            e.target.value = "";
          }}
        />
      </Flex>

      {existing.length > 0 && (
        <Text fontSize="xs" color={files.length ? "orange.500" : "gray.500"} mt={2}>
          {files.length
            ? t("images.willReplace", { count: existing.length })
            : t("images.kept")}
        </Text>
      )}

      {(previews.length > 0 || showExisting) && (
        <SimpleGrid columns={{ base: 3, sm: 4, md: 5 }} spacing={2} mt={3}>
          {showExisting &&
            existing.map((src, i) => (
              <Box key={src} position="relative" borderRadius="lg" overflow="hidden" h="72px" opacity={0.85}>
                <Image src={src} alt="" w="full" h="full" objectFit="cover" />
                {i === 0 && (
                  <Text position="absolute" bottom={0} left={0} right={0} fontSize="2xs" bg="blackAlpha.600" color="white" textAlign="center">
                    {t("images.cover")}
                  </Text>
                )}
              </Box>
            ))}
          {previews.map((p, i) => (
            <Box key={p.url} position="relative" borderRadius="lg" overflow="hidden" h="72px" role="group">
              <Image src={p.url} alt={p.file.name} w="full" h="full" objectFit="cover" />
              {i === 0 && (
                <Text position="absolute" bottom={0} left={0} right={0} fontSize="2xs" bg="blackAlpha.600" color="white" textAlign="center">
                  {t("images.cover")}
                </Text>
              )}
              <IconButton
                aria-label={t("images.remove", { name: p.file.name })}
                icon={<FaTimes />}
                size="xs"
                position="absolute"
                top={1}
                right={1}
                borderRadius="full"
                colorScheme="blackAlpha"
                bg="blackAlpha.700"
                color="white"
                onClick={(e) => {
                  e.stopPropagation();
                  onChange(files.filter((f) => f !== p.file));
                }}
              />
            </Box>
          ))}
        </SimpleGrid>
      )}
    </Box>
  );
}

export default ImagePicker;
