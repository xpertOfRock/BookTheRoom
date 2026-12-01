import React, { useEffect, useState, useRef } from "react";
import { useParams, useNavigate } from "react-router-dom";
import Slider from "react-slick";
import Lightbox from "yet-another-react-lightbox";
import "yet-another-react-lightbox/styles.css";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faChevronLeft, faChevronRight } from "@fortawesome/free-solid-svg-icons";
import { fetchHotel } from "../../services/hotels";
import { fetchRooms } from "../../services/rooms";
import { postComment } from "../../services/comments";
import { getCurrentUserId } from "../../services/auth";
import RoomsSection from "../../components/hotel/subcomponents/HotelDetails/RoomsSection";
import CommentSection from "../../components/shared/CommentsSection";
import ImagesSection from "../../components/shared/ImagesSection";
import {
  Box,
  Button,
  Grid,
  Heading,
  HStack,
  Skeleton,
  SkeletonText,
  Text,
  VStack,
  Flex,
} from "@chakra-ui/react";
import EmptyState from "../../components/ui/EmptyState";
import { StarRating } from "../../components/ui/PropertyCard";
import "slick-carousel/slick/slick.css";
import "slick-carousel/slick/slick-theme.css";

function HotelDetails() {
  const { id } = useParams();
  const navigate = useNavigate();
  const sliderRef = useRef(null);
  const [hotel, setHotel] = useState(null);
  const [loading, setLoading] = useState(true);
  const [rooms, setRooms] = useState([]);
  const [filter, setFilter] = useState({ search: "", sortItem: "name", sortOrder: "asc", categories: [], minPrice: null, maxPrice: null, checkIn: null, checkOut: null });
  const defaultCheckIn = new Date(Date.now() + 86400000).toISOString().split("T")[0];
  const defaultCheckOut = new Date(Date.now() + 172800000).toISOString().split("T")[0];
  const [isLightboxOpen, setIsLightboxOpen] = useState(false);
  const [photoIndex, setPhotoIndex] = useState(0);
  const [redirectCheckIn, setCheckIn] = useState(defaultCheckIn);
  const [redirectCheckOut, setCheckOut] = useState(defaultCheckOut);
  const currentUserId = getCurrentUserId();

  const [roomsLoading, setRoomsLoading] = useState(true);

  useEffect(() => {
    (
      async () => {
      try {
        setHotel(
          await fetchHotel(id)
        );
      }catch(error) {
        console.log(error);
      }
      finally {
        setLoading(false);
      }
    })();
  }, [id]);

  // Show available rooms for the default dates right away instead of an empty list
  // until the user presses "Apply".
  useEffect(() => {
    let cancelled = false;
    setRoomsLoading(true);
    fetchRooms(id, { checkIn: defaultCheckIn, checkOut: defaultCheckOut })
      .then((data) => !cancelled && setRooms(data || []))
      .catch(() => !cancelled && setRooms([]))
      .finally(() => !cancelled && setRoomsLoading(false));
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  const handleFilterApply = async () => {
    setCheckIn(filter.checkIn);
    setCheckOut(filter.checkOut);
    setRoomsLoading(true);
    try {
      setRooms((await fetchRooms(id, filter)) || []);
    } catch {
      setRooms([]);
    } finally {
      setRoomsLoading(false);
    }
  };

  const hasRatedComments = Array.isArray(hotel?.comments) && hotel.comments.some(c => c.userId === currentUserId && c.userScore > 0);

  const sliderSettings = { dots: true, infinite: true, speed: 500, slidesToShow: 1, slidesToScroll: 1, arrows: false };

  const handleImageClick = index => { setPhotoIndex(index); setIsLightboxOpen(true); };
  const addComment = async payload => { await postComment(payload); setHotel(await fetchHotel(id)); };

  if (loading) {
    return (
      <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
        <Skeleton h="36px" w="40%" mb={6} />
        <Grid templateColumns={{ base: "1fr", xl: "1fr 1fr" }} gap={8}>
          <Skeleton h="432px" borderRadius="card" />
          <SkeletonText noOfLines={8} spacing={4} />
        </Grid>
      </Box>
    );
  }
  if (!hotel) {
    return (
      <Box maxW="xl" mx="auto" py={20} px={4}>
        <EmptyState
          title="Hotel not found"
          description="It may have been removed. Try another hotel."
          actionLabel="Back to hotels"
          onAction={() => navigate("/hotels")}
        />
      </Box>
    );
  }

  const { images = [], name, userScore, address, description } = hotel;
  const slides = images.map(src => ({ src }));

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
      <Button
        variant="ghost"
        size="sm"
        leftIcon={<FontAwesomeIcon icon={faChevronLeft} />}
        onClick={() => navigate("/hotels")}
        mb={3}
        ml={-3}
      >
        All hotels
      </Button>
      <Flex mb={8} direction={{ base: "column", md: "row" }} justify="space-between" align={{ md: "flex-end" }} gap={4}>
        <Box>
          <Heading size="2xl" noOfLines={2}>{name}</Heading>
          <HStack mt={2} spacing={4} color="gray.500" wrap="wrap">
            {hotel.rating > 0 && <StarRating value={hotel.rating} size={4} />}
            <Text>{address}</Text>
          </HStack>
        </Box>
        <Button
          size="lg"
          colorScheme="accent"
          onClick={() => document.getElementById("rooms")?.scrollIntoView({ behavior: "smooth" })}
          flexShrink={0}
        >
          See available rooms
        </Button>
      </Flex>

      <Grid templateColumns={{ base: "1fr", xl: "1fr 1fr" }} gap={8} mb={10}>
        <Box position="relative" role="group" h="432px" rounded="lg" overflow="hidden" boxShadow="lg">
          <Slider {...sliderSettings} ref={sliderRef}>
            {images.map((img, idx) => (
              <Box key={idx} h="432px" overflow="hidden">
                <img src={img} alt={`Slide ${idx+1}`} className="object-cover w-full h-full cursor-pointer" onClick={() => handleImageClick(idx)} />
              </Box>
            ))}
          </Slider>
          <Button position="absolute" left={2} top="50%" transform="translateY(-50%)" size="sm" bg="blackAlpha.600" color="white" _hover={{ bg: "blackAlpha.800" }} onClick={() => sliderRef.current.slickPrev()} aria-label="Prev" rounded="full"><FontAwesomeIcon icon={faChevronLeft} /></Button>
          <Button position="absolute" right={2} top="50%" transform="translateY(-50%)" size="sm" bg="blackAlpha.600" color="white" _hover={{ bg: "blackAlpha.800" }} onClick={() => sliderRef.current.slickNext()} aria-label="Next" rounded="full"><FontAwesomeIcon icon={faChevronRight} /></Button>
        </Box>
        <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 6, md: 8 }}>
          <VStack align="start" spacing={5}>
            <HStack spacing={3}>
              <Flex
                px={3}
                py={2}
                borderRadius="lg"
                bg={userScore > 0 ? "brand.600" : "gray.100"}
                color={userScore > 0 ? "white" : "gray.500"}
                fontWeight="bold"
                fontSize="lg"
              >
                {userScore > 0 ? userScore.toFixed(1) : "—"}
              </Flex>
              <Box>
                <Text fontWeight="semibold">{userScore > 0 ? "Guest score" : "No guest reviews yet"}</Text>
                <Text fontSize="sm" color="gray.500">
                  {hotel.comments?.length ?? 0} review{hotel.comments?.length === 1 ? "" : "s"}
                </Text>
              </Box>
            </HStack>
            <Box>
              <Heading size="sm" mb={2}>About this hotel</Heading>
              <Text color="gray.600" whiteSpace="pre-line">{description}</Text>
            </Box>
          </VStack>
        </Box>
      </Grid>

      <ImagesSection images={images} onImageClick={handleImageClick} />
      <Grid templateColumns={{ base: "1fr", lg: "2fr 1fr" }} gap={8} mt={6}>
        <Box id="rooms" scrollMarginTop="80px">
          <RoomsSection
            loading={roomsLoading}
            hotelId={hotel.id}
            filter={filter}
            setFilter={setFilter} 
            onApplyFilters={handleFilterApply} 
            rooms={rooms} 
            hotelName={name} 
            checkIn={redirectCheckIn} 
            checkOut={redirectCheckOut} 
          />
          </Box>
        <Box>
          <CommentSection
            property={hotel} 
            hasRatedComments={hasRatedComments} 
            currentUserId={currentUserId} 
            onAddComment={addComment} 
            propertyType={1} 
          />
          </Box>
      </Grid>
      <Lightbox open={isLightboxOpen} close={() => setIsLightboxOpen(false)} slides={slides} index={photoIndex} />
    </Box>
  );
}

export default HotelDetails;