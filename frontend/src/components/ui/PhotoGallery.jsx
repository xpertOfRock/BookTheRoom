import { useEffect, useState } from "react";
import { Badge, Box, Flex, HStack, Icon, IconButton, Image, Text } from "@chakra-ui/react";
import { FaChevronLeft, FaChevronRight, FaExpand, FaImage } from "react-icons/fa";
import { useTranslation } from "react-i18next";

/**
 * Main photo with arrows + a scrollable strip of thumbnails.
 * Replaces react-slick (its track caused horizontal page scroll on phones) and the separate
 * "More images" grid. Clicking the main photo calls onOpen(index) (lightbox).
 */
function PhotoGallery({ images = [], alt = "", onOpen, height = { base: "260px", md: "432px" } }) {
  const { t } = useTranslation();
  const photos = images.filter(Boolean);
  const [index, setIndex] = useState(0);

  useEffect(() => setIndex(0), [images]);

  if (photos.length === 0) {
    return (
      <Flex h={height} bg="brand.50" borderRadius="card" align="center" justify="center" direction="column" color="brand.300" gap={2}>
        <Icon as={FaImage} boxSize={12} />
        <Text>{t("listing.noPhotos")}</Text>
      </Flex>
    );
  }

  const go = (delta) => setIndex((i) => (i + delta + photos.length) % photos.length);

  return (
    <Box minW={0}>
      <Box
        position="relative"
        role="group"
        h={height}
        borderRadius="card"
        overflow="hidden"
        bg="gray.100"
        boxShadow="card"
        tabIndex={0}
        onKeyDown={(e) => {
          if (e.key === "ArrowLeft") go(-1);
          if (e.key === "ArrowRight") go(1);
        }}
        aria-label={t("images.gallery")}
      >
        <Image
          src={photos[index]}
          alt={t("images.photoAlt", { alt, number: index + 1 })}
          w="full"
          h="full"
          objectFit="cover"
          cursor={onOpen ? "zoom-in" : "default"}
          onClick={() => onOpen?.(index)}
        />

        {photos.length > 1 && (
          <>
            <IconButton
              aria-label={t("images.previous")}
              icon={<FaChevronLeft />}
              position="absolute"
              left={3}
              top="50%"
              transform="translateY(-50%)"
              borderRadius="full"
              size="sm"
              bg="whiteAlpha.900"
              color="gray.800"
              _hover={{ bg: "white" }}
              boxShadow="md"
              onClick={() => go(-1)}
            />
            <IconButton
              aria-label={t("images.next")}
              icon={<FaChevronRight />}
              position="absolute"
              right={3}
              top="50%"
              transform="translateY(-50%)"
              borderRadius="full"
              size="sm"
              bg="whiteAlpha.900"
              color="gray.800"
              _hover={{ bg: "white" }}
              boxShadow="md"
              onClick={() => go(1)}
            />
          </>
        )}

        <HStack position="absolute" bottom={3} right={3} spacing={2}>
          <Badge bg="blackAlpha.700" color="white" borderRadius="md" px={2} py={1} textTransform="none">
            {index + 1} / {photos.length}
          </Badge>
          {onOpen && (
            <IconButton
              aria-label={t("images.fullScreen")}
              icon={<FaExpand />}
              size="xs"
              bg="blackAlpha.700"
              color="white"
              _hover={{ bg: "blackAlpha.800" }}
              onClick={() => onOpen(index)}
            />
          )}
        </HStack>
      </Box>

      {photos.length > 1 && (
        <HStack spacing={2} mt={3} overflowX="auto" pb={1} sx={{ scrollbarWidth: "thin" }}>
          {photos.map((src, i) => (
            <Box
              as="button"
              type="button"
              key={`${src}-${i}`}
              flexShrink={0}
              w={{ base: "64px", md: "88px" }}
              h={{ base: "48px", md: "64px" }}
              borderRadius="lg"
              overflow="hidden"
              borderWidth="2px"
              borderColor={i === index ? "brand.500" : "transparent"}
              opacity={i === index ? 1 : 0.7}
              _hover={{ opacity: 1 }}
              transition="all 0.15s"
              onClick={() => setIndex(i)}
              aria-label={t("images.show", { number: i + 1 })}
            >
              <Image src={src} alt="" w="full" h="full" objectFit="cover" loading="lazy" />
            </Box>
          ))}
        </HStack>
      )}
    </Box>
  );
}

export default PhotoGallery;
